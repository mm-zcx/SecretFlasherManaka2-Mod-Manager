# Glossary Map

_创建：2026-12-08。本仓库按 multi-context 布局（见 docs/agents/domain.md）：根目录 GLOSSARY-MAP.md 指向各上下文的 GLOSSARY.md；系统级决策放 docs/adr/，子项目级决策放 <sub-project>/docs/adr/。术语在决策会话中随议随更。_

## Contexts

- [产品全局（雷赛卡2 mod 生态）](./GLOSSARY.md)：围绕游戏《雷赛卡2 / Secret Flasher Manaka》1.1.3 的 mod 规范、分类法、启动器与 AI 生成技能（skill）的共用语言。目前仓库只有这一个上下文，产品级与各子项目的术语暂同在此处。

## Relationships

- **当前**：只有一个上下文，无跨上下文关系。
- **将来拆分规则**：出现子项目目录（如 `skill/`、`launcher/`）时，只把该子项目内部才用的术语迁入其 `<sub-project>/GLOSSARY.md`；产品级术语（游戏、原版基线、mod、mod.json、分类轴、承载形式、整合包、升级包、mod 规范等）留在根。系统级决策写 `docs/adr/`，子项目级决策写 `<sub-project>/docs/adr/`。
- **预期的上下文关系（拆分后成立）**：
  - **skill → mod 规范**：skill 的产出必须符合 mod 规范，校验器按规范判定
  - **launcher → mod 规范**：启动器按规范做依赖/冲突检测（不做排序）
  - **launcher ↔ skill**：只通过 mod 包（文件）耦合，没有代码依赖；启动器不内置 AI
