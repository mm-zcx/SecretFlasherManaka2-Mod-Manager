using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Sfm2.Launcher.Core;

public sealed record PluginDependency(string Guid, string? MinimumVersion, int Flags, bool IsSoft);

/// <summary>BepInEx.BepInDependency.DependencyFlags 的取值（不要凭记忆写：HardDependency = 1，SoftDependency = 2）。</summary>
public static class DependencyFlags
{
    public const int HardDependencyFlag = 1;
    public const int SoftDependencyFlag = 2;
}

public sealed record PluginMetadata(
    string DllPath,
    string AssemblyName,
    string AssemblyVersion,
    string TypeFullName,
    string Guid,
    string Name,
    string Version,
    IReadOnlyList<PluginDependency> Dependencies);

/// <summary>
/// 只读 DLL 元数据（M12）：System.Reflection.Metadata 的 PEReader + MetadataReader，绝不加载、绝不执行 mod 代码。
/// 改写自 docs/research/probe-srm-plugin-metadata.md 的探针：特性构造器是 MemberReference，按 simple name 匹配
/// BepInPlugin / BIPInPlugin / BepInDependency / BIPInDependency；参数用 ICustomAttributeTypeProvider 解码，
/// 因此 BepInDependency(guid, flags) 与 BepInDependency(guid, version) 两种构造器都能正确区分。
/// </summary>
public static class SrmMetadataReader
{
    private static readonly string[] PluginAttrNames = { "BepInPlugin", "BIPInPlugin" };
    private static readonly string[] DepAttrNames = { "BepInDependency", "BIPInDependency" };

    /// <summary>读一个 DLL。返回 false 表示不是带元数据的 .NET 程序集（error 说明原因，原生 DLL 为 null）。</summary>
    public static bool TryRead(string dllPath, out IReadOnlyList<PluginMetadata> plugins, out string? error)
    {
        plugins = Array.Empty<PluginMetadata>();
        error = null;
        try
        {
            using var fs = File.OpenRead(dllPath);
            using var pe = new PEReader(fs);
            if (!pe.HasMetadata) { error = null; return false; }
            var md = pe.GetMetadataReader();
            plugins = Read(md, dllPath, out error);
            return true;
        }
        catch (BadImageFormatException ex) { error = "不是合法的 PE/.NET 程序集: " + ex.Message; return false; }
        catch (IOException ex) { error = "读取失败: " + ex.Message; return false; }
        catch (UnauthorizedAccessException ex) { error = "无权读取: " + ex.Message; return false; }
    }

    /// <summary>诊断用：打印程序集名、全部自定义特性的类型名与读到的插件/依赖。</summary>
    public static Outcome Describe(string dllPath)
    {
        var o = new Outcome { Ok = true };
        try
        {
            using var fs = File.OpenRead(dllPath);
            using var pe = new PEReader(fs);
            if (!pe.HasMetadata) { o.Lines.Add("[提示] DLLINFO path=" + dllPath + " managed=no（原生 DLL 或没有 .NET 元数据）"); return o; }
            var md = pe.GetMetadataReader();
            if (!md.IsAssembly) { o.Lines.Add("[提示] DLLINFO path=" + dllPath + " assembly=no"); return o; }
            var ad = md.GetAssemblyDefinition();
            o.Lines.Add("[信息] DLLINFO path=" + dllPath + " assembly=" + md.GetString(ad.Name) + " asmVersion=" + ad.Version);
            var names = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var caHandle in md.CustomAttributes)
            {
                var n = ResolveAttrSimpleName(md, md.GetCustomAttribute(caHandle)) ?? "?";
                names[n] = names.TryGetValue(n, out var c) ? c + 1 : 1;
            }
            o.Lines.Add("[信息] ATTR_TYPES count=" + string.Join(",", names.Select(kv => kv.Key + "x" + kv.Value)));

            var plugins = Read(md, dllPath, out var error);
            if (plugins.Count == 0) { o.Lines.Add("[提示] NO_PLUGIN_ATTRIBUTE（没有 BepInPlugin 特性）"); }
            foreach (var p in plugins)
            {
                o.Lines.Add("[OK] PLUGIN guid=" + p.Guid + " name=" + p.Name + " version=" + p.Version + " type=" + p.TypeFullName);
                foreach (var d in p.Dependencies)
                    o.Lines.Add("[信息] DEPENDS_ON guid=" + d.Guid + " minVersion=" + (d.MinimumVersion ?? "-") + " soft=" + (d.IsSoft ? "yes" : "no") + " flags=" + d.Flags);
            }
            if (error is not null) { o.Lines.Add("[错误] DECODE_ERROR " + error); o.Ok = false; }
        }
        catch (Exception ex) { o.Lines.Add("[错误] DLLINFO_READ_FAILED " + ex.Message); o.Ok = false; }
        return o;
    }

    private static IReadOnlyList<PluginMetadata> Read(MetadataReader md, string dllPath, out string? error)
    {
        error = null;
        string asmName = "", asmVersion = "";
        if (!md.IsAssembly)
        {
            error = "不是程序集（没有 AssemblyDefinition）";
            return Array.Empty<PluginMetadata>();
        }
        var ad = md.GetAssemblyDefinition();
        asmName = md.GetString(ad.Name);
        asmVersion = ad.Version.ToString();

        var pluginAttr = new Dictionary<string, CustomAttribute>(StringComparer.Ordinal);
        var depAttrs = new Dictionary<string, List<CustomAttribute>>(StringComparer.Ordinal);
        var decodeErrors = new List<string>();

        foreach (var caHandle in md.CustomAttributes)
        {
            var ca = md.GetCustomAttribute(caHandle);
            string? simple = ResolveAttrSimpleName(md, ca);
            if (simple is null) continue;
            bool isPlugin = Array.IndexOf(PluginAttrNames, simple) >= 0;
            bool isDep = Array.IndexOf(DepAttrNames, simple) >= 0;
            if (!isPlugin && !isDep) continue;
            string? owner = DeclaringTypeFullName(md, ca.Parent);
            if (owner is null) continue;
            if (isPlugin) pluginAttr[owner] = ca;
            else
            {
                if (!depAttrs.TryGetValue(owner, out var l)) depAttrs[owner] = l = new List<CustomAttribute>();
                l.Add(ca);
            }
        }

        var result = new List<PluginMetadata>();
        foreach (var kv in pluginAttr)
        {
            CustomAttributeValue<object> v;
            try { v = kv.Value.DecodeValue(ObjProvider.Instance); }
            catch (Exception ex) { decodeErrors.Add(kv.Key + ": BepInPlugin 参数解码失败 " + ex.Message); continue; }
            var args = v.FixedArguments;
            string guid = ArgString(args, 0), name = ArgString(args, 1), ver = ArgString(args, 2);
            var deps = new List<PluginDependency>();
            if (depAttrs.TryGetValue(kv.Key, out var list))
            {
                foreach (var dca in list)
                {
                    try
                    {
                        var dv = dca.DecodeValue(ObjProvider.Instance);
                        var da = dv.FixedArguments;
                        string dguid = ArgString(da, 0);
                        // BepInEx DependencyFlags（游戏自带 BepInEx.Core 6.0.0.0，只读反射核对过）：HardDependency = 1，SoftDependency = 2；
                        // 不写 flags 时就是硬依赖。两个构造函数：(guid, flags) → 第二个参数是整数；(guid, version) → 第二个参数是字符串。
                        string? minVer = null; int flags = DependencyFlags.HardDependencyFlag;
                        if (da.Length >= 2)
                        {
                            var second = da[1].Value;
                            if (second is string s2) minVer = s2;
                            else if (second is int i2) flags = i2;
                            else if (second != null && second.GetType().IsEnum) flags = (int)second;
                        }
                        deps.Add(new PluginDependency(dguid, minVer, flags, (flags & DependencyFlags.SoftDependencyFlag) != 0));
                    }
                    catch (Exception ex)
                    {
                        decodeErrors.Add(kv.Key + ": BepInDependency 参数解码失败 " + ex.Message);
                    }
                }
            }
            result.Add(new PluginMetadata(dllPath, asmName, asmVersion, kv.Key, guid, name, ver, deps));
        }
        if (decodeErrors.Count > 0) error = string.Join("; ", decodeErrors);
        return result;
    }

    private static string ArgString(ImmutableArray<CustomAttributeTypedArgument<object>> args, int i)
        => i < args.Length && args[i].Value is string s ? s : "";

    private static string? ResolveAttrSimpleName(MetadataReader md, CustomAttribute ca)
    {
        var ctor = ca.Constructor;
        switch (ctor.Kind)
        {
            case HandleKind.MethodDefinition:
                {
                    var mdef = md.GetMethodDefinition((MethodDefinitionHandle)ctor);
                    var decl = mdef.GetDeclaringType();
                    if (decl.IsNil) return null;
                    var td = md.GetTypeDefinition(decl);
                    return md.GetString(td.Name);
                }
            case HandleKind.MemberReference:
                {
                    var mref = md.GetMemberReference((MemberReferenceHandle)ctor);
                    var parent = mref.Parent;
                    if (parent.Kind != HandleKind.TypeReference) return null;
                    var tr = md.GetTypeReference((TypeReferenceHandle)parent);
                    return md.GetString(tr.Name);
                }
            default: return null;
        }
    }

    /// <summary>
    /// 特性挂在谁身上：类上的特性 Parent 就是 TypeDefinition（BepInPlugin 实测如此），
    /// 方法 / 字段上的特性要再取声明类型（属性 / 事件上的与本任务无关，不处理）。
    /// </summary>
    private static string? DeclaringTypeFullName(MetadataReader md, EntityHandle parent)
    {
        TypeDefinitionHandle? tdh;
        switch (parent.Kind)
        {
            case HandleKind.TypeDefinition: tdh = (TypeDefinitionHandle)parent; break;
            case HandleKind.MethodDefinition: tdh = md.GetMethodDefinition((MethodDefinitionHandle)parent).GetDeclaringType(); break;
            case HandleKind.FieldDefinition: tdh = md.GetFieldDefinition((FieldDefinitionHandle)parent).GetDeclaringType(); break;
            default: return null;
        }
        if (tdh is null) return null;
        var td = md.GetTypeDefinition(tdh.Value);
        var ns = md.GetString(td.Namespace);
        var n = md.GetString(td.Name);
        return ns.Length > 0 ? ns + "." + n : n;
    }

    private sealed class ObjProvider : ICustomAttributeTypeProvider<object>
    {
        public static readonly ObjProvider Instance = new ObjProvider();
        public object GetSystemType() => "system";
        public object GetPrimitiveType(PrimitiveTypeCode code) => code;
        public object GetSZArrayType(object elementType) => elementType.ToString() + "[]";
        public object GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
            => "typedef:" + reader.GetString(reader.GetTypeDefinition(handle).Name);
        public object GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
            => "typeref:" + reader.GetString(reader.GetTypeReference(handle).Name);
        public object GetTypeFromSerializedName(string name) => name;
        // BepInEx 的 DependencyFlags 底层类型是 int
        public PrimitiveTypeCode GetUnderlyingEnumType(object type) => PrimitiveTypeCode.Int32;
        public bool IsSystemType(object type) => false;
    }
}
