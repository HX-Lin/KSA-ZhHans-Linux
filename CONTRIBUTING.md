# 贡献指南

欢迎为 `KSA-ZhHans-Linux` 提交翻译改进、Linux 兼容性修复与文档补充。

## 译文规范

1. 翻译文件位于 `Languages/zh-CN.resx`。
2. 保持所有 `<data name="...">` 键名不变，保持 `<comment>` 中的英文原文不变以便后续版本对比。
3. 必须完整保留 `{Vehicle}`、`{Margin}`、`{KittenDays}` 等大括号占位符及大小写，不可翻译或删改占位符名称。
4. 保持原有 XML / ResX 2.0 结构不变。

## 提交前检查

提交翻译或字体调整前，请运行：

```bash
python3 tools/validate-resx.py
```

若新增译文包含了当前字体子集中未收录的汉字或符号，请运行：

```bash
./tools/build-font-subset.sh
python3 tools/validate-resx.py
```

若修改了 C# 加载器源码，请运行构建测试：

```bash
./tools/build.sh
```

## 注意事项

- 切勿将 `KSA.dll`、`Brutal.*.dll`、`KSA-ZhHans.Loader.dll`、`dist/` 或 `tools/font-source/` 提交到 Git 仓库。
- 欢迎参考或同步上游 [GaiusCassiusLonginus/KSA-ZhHans](https://github.com/GaiusCassiusLonginus/KSA-ZhHans) 的术语与改动，并保持 MIT / OFL 许可证合规。
