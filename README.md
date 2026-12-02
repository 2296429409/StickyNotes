# StickyNotes

Windows 10/11 上的轻量级 Markdown 便签本。Fluent 界面、深色模式、实时预览、图片粘贴与全局截图、左右分屏、导出 Word。

## 功能特性

- **便签管理**：新建、关闭（保留本地文件）、删除（可选同时删文件），左侧列表按标题或内容搜索，拖动调整顺序
- **自动保存**：正文变更 600ms 防抖写入 SQLite，退出前强制落盘，避免丢字
- **文件关联**：菜单打开或直接把 `.md` / `.txt` / 代码文件拖进窗口；自动识别 UTF-8 / UTF-8 BOM / UTF-16 / GBK 编码，保存时按原编码回写；支持另存为、用其他应用打开、打开所在文件夹
- **编辑器**：AvalonEdit 语法高亮（按扩展名）、行号、自动换行、当前行高亮、查找替换面板、IDEA 风格键位
- **图片**：`Ctrl + V` 直接粘贴剪贴板图片；全局热键截图（默认 `Ctrl + Alt + A`，可在设置中修改）框选区域后自动插入光标处，并同步到剪贴板
- **实时预览**：WebView2 + Markdig 渲染，深浅色阅读样式，刷新时保持滚动位置，`attachments/` 图片走虚拟主机映射
- **左右分屏**：同时对照两条便签，可把列表项拖到右侧分屏
- **导出 Word**：Markdown 转 docx，支持标题、列表、表格、代码块、引用、图片，并插入自动目录域（打开后按 F9 更新）
- **拖出导出**：把便签从列表拖到资源管理器，即可得到 `.md` 文件
- **界面**：WPF-UI Fluent 2 外观，浅色 / 深色 / 跟随系统三态切换，Windows 11 Mica 材质与圆角；窗口置顶；侧栏、预览、分屏拖到最小宽度自动收起

## 技术栈

| 层 | 技术 |
| --- | --- |
| 表现层 | .NET 10 + WPF + [WPF-UI 4](https://github.com/lepoco/wpfui)（Fluent 2 / Mica） |
| 编辑器 | [AvalonEdit](https://github.com/icsharpcode/AvalonEdit) + 自定义 IDEA 键位 |
| Markdown | Markdig（高级扩展）+ WebView2 |
| Word 导出 | DocumentFormat.OpenXml |
| 存储 | SQLite（Microsoft.Data.Sqlite，便签）+ JSON（设置），位于 `%AppData%\StickyNotes` |
| 差异对比 | DiffPlex（`ITextDiffService` 已就绪，尚未接入界面） |
| 架构 | MVVM（CommunityToolkit.Mvvm）+ 分层 + Microsoft.Extensions.Hosting DI |

## 环境要求

- Windows 10 1809 及以上 / Windows 11
- .NET 10 SDK（运行发布包则不需要）
- WebView2 Runtime（Windows 11 与较新的 Windows 10 已内置）

## 快速开始

```powershell
dotnet build StickyNotes.slnx
dotnet run --project src/StickyNotes.App
```

发布单文件（自包含，产物在 `src/StickyNotes.App/bin/Release/net10.0-windows/win-x64/publish`）：

```powershell
dotnet publish src/StickyNotes.App -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## 快捷键

| 快捷键 | 功能 |
| --- | --- |
| `Ctrl + N` | 新建便签 |
| `Ctrl + O` | 打开文件 |
| `Ctrl + S` | 立即保存 |
| `Ctrl + V` | 粘贴（剪贴板是图片时自动存为附件并插入 `![](...)`） |
| `Ctrl + F` | 查找替换 |
| `Ctrl + D` | 复制当前行 |
| `Ctrl + Y` | 删除当前行（覆盖默认重做） |
| `Alt + Shift + ↑ / ↓` | 上下移动当前行 |
| `Ctrl + /` | 切换 `<!-- -->` 注释 |
| `Ctrl + W` | 扩展选区：词 → 行 → 段落 → 全文 |
| `Ctrl + Shift + W` | 收缩选区 |
| `Ctrl + Alt + A` | 全局截图（默认值，可在「文件 → 设置」中修改） |

## 数据位置

```
%AppData%\StickyNotes\
├─ notes.db          # 便签正文（SQLite）
├─ settings.json     # 主题、布局、置顶、截图热键等偏好
├─ attachments\      # 粘贴与截图的 PNG 图片
├─ notes\            # 预留：导出的 .md 纯文件
└─ WebView2\         # 预览控件用户数据
```

## 目录结构

```
src/
├─ StickyNotes.Core/            # 领域模型、接口、编码探测与文本读写，无 UI 依赖
├─ StickyNotes.Application/     # 用例编排：便签服务、差异计算
├─ StickyNotes.Infrastructure/  # SQLite / JSON 存储、Markdig 渲染、Word 导出
├─ StickyNotes.Platform/        # Win32 互操作：Mica、圆角、深色标题栏
└─ StickyNotes.App/             # WPF 表现层
   ├─ Views/                    # 主窗口、设置窗口
   ├─ ViewModels/               # MainViewModel、NoteViewModel
   ├─ Controls/                 # Markdown 编辑器与预览控件
   ├─ Editor/                   # IDEA 键位映射
   ├─ Screenshot/               # 截图选区遮罩窗
   └─ Services/                 # 主题、屏幕捕获、附件存储
```

## 后续迭代

1. 文件对比视图：`ITextDiffService` 已可用，待用 AvalonEdit 双栏 + 行背景着色呈现
2. 截图标注：当前只支持框选，计划补充箭头、矩形、马赛克
3. 自定义背景图与 Acrylic 背景：`AppSettings.Backdrop` / `BackgroundImagePath` 已预留
4. 便签固定与标签、全文搜索
5. 命令面板（`Ctrl + Shift + A`）

## 许可证

[MIT](LICENSE)
