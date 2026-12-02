using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MdTable = Markdig.Extensions.Tables.Table;
using MdTableCell = Markdig.Extensions.Tables.TableCell;
using MdTableRow = Markdig.Extensions.Tables.TableRow;
using StickyNotes.Core.Abstractions;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace StickyNotes.Infrastructure.Word;

/// <summary>Markdig AST 到 docx 的转换，标题带 outline level 以便生成自动目录。</summary>
public sealed class WordExporter : IWordExporter
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    public Task ExportAsync(
        string markdown,
        string outputPath,
        string title,
        string imageBaseDirectory,
        CancellationToken cancellationToken = default)
        => Task.Run(() => Export(markdown, outputPath, title, imageBaseDirectory), cancellationToken);

    private static void Export(string markdown, string outputPath, string title, string imageBaseDirectory)
    {
        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var document = WordprocessingDocument.Create(outputPath, WordprocessingDocumentType.Document);

        var mainPart = document.AddMainDocumentPart();
        mainPart.Document = new Document();
        var body = mainPart.Document.AppendChild(new Body());

        var stylesPart = mainPart.AddNewPart<StyleDefinitionsPart>();
        stylesPart.Styles = BuildStyles();
        stylesPart.Styles.Save();

        var settingsPart = mainPart.AddNewPart<DocumentSettingsPart>();
        settingsPart.Settings = new Settings(new UpdateFieldsOnOpen { Val = true });
        settingsPart.Settings.Save();

        body.AppendChild(new Paragraph(
            new ParagraphProperties(new ParagraphStyleId { Val = "Title" }),
            new Run(new Text(title) { Space = SpaceProcessingModeValues.Preserve })));

        body.AppendChild(new Paragraph(
            new ParagraphProperties(new ParagraphStyleId { Val = "TOCHeading" }),
            new Run(new Text("目录"))));

        body.AppendChild(BuildTocField());
        body.AppendChild(new Paragraph(new Run(new Break { Type = BreakValues.Page })));

        var context = new ExportContext(mainPart, body, imageBaseDirectory);
        var ast = Markdig.Markdown.Parse(markdown ?? string.Empty, Pipeline);

        foreach (var block in ast)
        {
            context.WriteBlock(block);
        }

        mainPart.Document.Save();
    }

    private static Paragraph BuildTocField()
    {
        return new Paragraph(
            new ParagraphProperties(new SpacingBetweenLines { After = "240" }),
            new Run(new FieldChar { FieldCharType = FieldCharValues.Begin }),
            new Run(new FieldCode(" TOC \\o \"1-3\" \\h \\z \\u ") { Space = SpaceProcessingModeValues.Preserve }),
            new Run(new FieldChar { FieldCharType = FieldCharValues.Separate }),
            new Run(new Text("打开文档后按 F9 更新域即可生成目录")),
            new Run(new FieldChar { FieldCharType = FieldCharValues.End }));
    }

    private static Styles BuildStyles()
    {
        var defaults = new DocDefaults(
            new RunPropertiesDefault(
                new RunPropertiesBaseStyle(
                    new RunFonts
                    {
                        Ascii = "Calibri",
                        HighAnsi = "Calibri",
                        EastAsia = "微软雅黑"
                    },
                    new FontSize { Val = "22" },
                    new FontSizeComplexScript { Val = "22" })),
            new ParagraphPropertiesDefault(
                new ParagraphPropertiesBaseStyle(
                    new SpacingBetweenLines { After = "120", Line = "320", LineRule = LineSpacingRuleValues.Auto })));

        return new Styles(
            defaults,
            new Style(
                new StyleName { Val = "Normal" },
                new StyleParagraphProperties(new SpacingBetweenLines { After = "120" }))
            {
                Type = StyleValues.Paragraph,
                StyleId = "Normal",
                Default = true
            },
            new Style(
                new StyleName { Val = "Title" },
                new BasedOn { Val = "Normal" },
                new StyleParagraphProperties(
                    new SpacingBetweenLines { Before = "2400", After = "400" },
                    new Justification { Val = JustificationValues.Center }),
                new StyleRunProperties(new Bold(), new FontSize { Val = "52" }))
            {
                Type = StyleValues.Paragraph,
                StyleId = "Title"
            },
            BuildHeading("Heading1", "heading 1", 0, "36", "480", "200"),
            BuildHeading("Heading2", "heading 2", 1, "30", "360", "160"),
            BuildHeading("Heading3", "heading 3", 2, "26", "280", "120"),
            new Style(
                new StyleName { Val = "TOC Heading" },
                new BasedOn { Val = "Normal" },
                new StyleParagraphProperties(new SpacingBetweenLines { Before = "240", After = "200" }),
                new StyleRunProperties(new Bold(), new FontSize { Val = "32" }))
            {
                Type = StyleValues.Paragraph,
                StyleId = "TOCHeading"
            },
            new Style(
                new StyleName { Val = "List Paragraph" },
                new BasedOn { Val = "Normal" },
                new StyleParagraphProperties(new SpacingBetweenLines { After = "60" }))
            {
                Type = StyleValues.Paragraph,
                StyleId = "ListParagraph"
            },
            new Style(
                new StyleName { Val = "Quote" },
                new BasedOn { Val = "Normal" },
                new StyleParagraphProperties(new SpacingBetweenLines { After = "120" }),
                new StyleRunProperties(new Italic(), new Color { Val = "555555" }))
            {
                Type = StyleValues.Paragraph,
                StyleId = "Quote"
            },
            new Style(
                new StyleName { Val = "Table Grid" },
                new BasedOn { Val = "TableNormal" },
                new StyleTableProperties(
                    new TableBorders(
                        new TopBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 },
                        new LeftBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 },
                        new BottomBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 },
                        new RightBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 },
                        new InsideHorizontalBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 },
                        new InsideVerticalBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 })))
            {
                Type = StyleValues.Table,
                StyleId = "TableGrid"
            });
    }

    private static Style BuildHeading(string styleId, string name, int outlineLevel, string size, string before, string after)
    {
        return new Style(
            new StyleName { Val = name },
            new BasedOn { Val = "Normal" },
            new NextParagraphStyle { Val = "Normal" },
            new StyleParagraphProperties(
                new KeepNext(),
                new SpacingBetweenLines { Before = before, After = after },
                new OutlineLevel { Val = outlineLevel }),
            new StyleRunProperties(new Bold(), new FontSize { Val = size }))
        {
            Type = StyleValues.Paragraph,
            StyleId = styleId,
            Default = false
        };
    }

    private sealed class ExportContext(MainDocumentPart mainPart, Body body, string baseDirectory)
    {
        private int _imageId;

        public void WriteBlock(Block block)
        {
            switch (block)
            {
                case HeadingBlock heading:
                    WriteParagraph(heading.Inline, $"Heading{Math.Clamp(heading.Level, 1, 3)}");
                    break;

                case ParagraphBlock paragraph:
                    WriteParagraph(paragraph.Inline, null);
                    break;

                case ListBlock list:
                    WriteList(list);
                    break;

                case QuoteBlock quote:
                    foreach (var child in quote)
                    {
                        WriteQuote(child);
                    }
                    break;

                case FencedCodeBlock fenced:
                    WriteCode(fenced.Lines.ToString());
                    break;

                case CodeBlock code:
                    WriteCode(code.Lines.ToString());
                    break;

                case ThematicBreakBlock:
                    body.AppendChild(new Paragraph(new ParagraphProperties(
                        new ParagraphBorders(
                            new BottomBorder { Val = BorderValues.Single, Color = "CCCCCC", Size = 6, Space = 1 }))));
                    break;

                case MdTable table:
                    WriteTable(table);
                    break;

                case LeafBlock leaf when leaf.Inline is not null:
                    WriteParagraph(leaf.Inline, null);
                    break;
            }
        }

        private void WriteParagraph(ContainerInline? inline, string? styleId)
        {
            var paragraph = new Paragraph();

            if (styleId is not null)
            {
                paragraph.AppendChild(new ParagraphProperties(new ParagraphStyleId { Val = styleId }));
            }

            if (inline is not null)
            {
                AppendInlines(paragraph, inline, bold: false, italic: false, code: false);
            }

            body.AppendChild(paragraph);
        }

        private void WriteQuote(Block block)
        {
            if (block is not ParagraphBlock { Inline: not null } paragraphBlock)
            {
                WriteBlock(block);
                return;
            }

            var paragraph = new Paragraph(new ParagraphProperties(
                new ParagraphStyleId { Val = "Quote" },
                new Indentation { Left = "480" },
                new ParagraphBorders(new LeftBorder
                {
                    Val = BorderValues.Single,
                    Color = "AAAAAA",
                    Size = 12,
                    Space = 8
                })));

            AppendInlines(paragraph, paragraphBlock.Inline, bold: false, italic: true, code: false);
            body.AppendChild(paragraph);
        }

        private void WriteCode(string text)
        {
            foreach (var raw in (text ?? string.Empty).Split('\n'))
            {
                var line = raw.TrimEnd('\r');

                var paragraph = new Paragraph(new ParagraphProperties(
                    new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = "F4F4F4" },
                    new SpacingBetweenLines { After = "0", Line = "240", LineRule = LineSpacingRuleValues.Auto }));

                paragraph.AppendChild(new Run(
                    new RunProperties(new RunFonts { Ascii = "Consolas", HighAnsi = "Consolas" }),
                    new Text(line.Length == 0 ? " " : line) { Space = SpaceProcessingModeValues.Preserve }));

                body.AppendChild(paragraph);
            }
        }

        private void WriteList(ListBlock list)
        {
            var index = 1;

            foreach (var item in list.OfType<ListItemBlock>())
            {
                var paragraph = new Paragraph(new ParagraphProperties(
                    new ParagraphStyleId { Val = "ListParagraph" },
                    new Indentation { Left = "720", Hanging = "360" }));

                var prefix = list.IsOrdered ? $"{index}. " : "• ";
                paragraph.AppendChild(new Run(new Text(prefix)));

                foreach (var child in item)
                {
                    if (child is ParagraphBlock { Inline: not null } paragraphBlock)
                    {
                        AppendInlines(paragraph, paragraphBlock.Inline, bold: false, italic: false, code: false);
                        break;
                    }
                }

                body.AppendChild(paragraph);
                index++;
            }
        }

        private void WriteTable(MdTable table)
        {
            var wordTable = new Table();
            wordTable.AppendChild(new TableProperties(
                new TableStyle { Val = "TableGrid" },
                new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
                new TableBorders(
                    new TopBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 },
                    new LeftBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 },
                    new BottomBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 },
                    new RightBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 },
                    new InsideHorizontalBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 },
                    new InsideVerticalBorder { Val = BorderValues.Single, Color = "BFBFBF", Size = 4 })));

            foreach (var row in table.OfType<MdTableRow>())
            {
                var wordRow = new TableRow();

                foreach (var cell in row.OfType<MdTableCell>())
                {
                    var wordCell = new TableCell(
                        new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Auto }));

                    var wrote = false;
                    foreach (var child in cell)
                    {
                        if (child is ParagraphBlock { Inline: not null } paragraphBlock)
                        {
                            var cellParagraph = new Paragraph();
                            AppendInlines(cellParagraph, paragraphBlock.Inline, bold: false, italic: false, code: false);
                            wordCell.AppendChild(cellParagraph);
                            wrote = true;
                        }
                    }

                    if (!wrote)
                    {
                        wordCell.AppendChild(new Paragraph());
                    }

                    wordRow.AppendChild(wordCell);
                }

                wordTable.AppendChild(wordRow);
            }

            body.AppendChild(wordTable);

            // 表后留一点空，避免与下一段贴在一起
            body.AppendChild(new Paragraph(new ParagraphProperties(new SpacingBetweenLines { After = "0" })));
        }

        private void AppendInlines(
            Paragraph paragraph,
            ContainerInline inline,
            bool bold,
            bool italic,
            bool code)
        {
            foreach (var child in inline)
            {
                switch (child)
                {
                    case LiteralInline literal:
                        paragraph.AppendChild(CreateRun(literal.Content.ToString(), bold, italic, code));
                        break;

                    case EmphasisInline emphasis:
                        var isBold = bold || emphasis.DelimiterCount >= 2;
                        var isItalic = italic || emphasis.DelimiterCount == 1;
                        var holder = new Paragraph();
                        AppendInlines(holder, emphasis, isBold, isItalic, code);
                        foreach (var run in holder.Elements<Run>().ToList())
                        {
                            holder.RemoveChild(run);
                            paragraph.AppendChild(run);
                        }

                        break;

                    case CodeInline codeInline:
                        var codeRun = new Run(
                            new RunProperties(
                                new RunFonts { Ascii = "Consolas", HighAnsi = "Consolas" },
                                new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = "F2F2F2" }),
                            new Text(codeInline.Content ?? string.Empty));
                        paragraph.AppendChild(codeRun);
                        break;

                    case LinkInline { IsImage: true } image:
                        AppendImage(paragraph, image.Url ?? string.Empty);
                        break;

                    case LinkInline link:
                        AppendInlines(paragraph, link, bold, italic, code);
                        if (!string.IsNullOrWhiteSpace(link.Url))
                        {
                            paragraph.AppendChild(CreateRun($" ({link.Url})", bold: false, italic: false, code: false));
                        }

                        break;

                    case LineBreakInline lineBreak:
                        paragraph.AppendChild(new Run(new Break { Type = lineBreak.IsHard ? BreakValues.TextWrapping : BreakValues.TextWrapping }));
                        break;

                    case ContainerInline container:
                        AppendInlines(paragraph, container, bold, italic, code);
                        break;

                    case LeafInline leaf when leaf.ToString() is { Length: > 0 } text:
                        paragraph.AppendChild(CreateRun(text, bold, italic, code));
                        break;
                }
            }
        }

        private static Run CreateRun(string text, bool bold, bool italic, bool code)
        {
            var properties = new RunProperties();

            if (bold)
            {
                properties.AppendChild(new Bold());
            }

            if (italic)
            {
                properties.AppendChild(new Italic());
            }

            if (code)
            {
                properties.AppendChild(new RunFonts { Ascii = "Consolas", HighAnsi = "Consolas" });
            }

            var run = new Run();
            if (properties.HasChildren)
            {
                run.AppendChild(properties);
            }

            run.AppendChild(new Text(text) { Space = SpaceProcessingModeValues.Preserve });
            return run;
        }

        private void AppendImage(Paragraph paragraph, string url)
        {
            var path = ResolveImagePath(url);

            if (path is null || !File.Exists(path))
            {
                paragraph.AppendChild(CreateRun($"[图片: {url}]", bold: false, italic: false, code: false));
                return;
            }

            try
            {
                var partType = Path.GetExtension(path).ToLowerInvariant() switch
                {
                    ".jpg" or ".jpeg" => ImagePartType.Jpeg,
                    ".gif" => ImagePartType.Gif,
                    ".bmp" => ImagePartType.Bmp,
                    ".webp" => ImagePartType.Png,
                    _ => ImagePartType.Png
                };

                var imagePart = mainPart.AddImagePart(partType);
                using (var stream = File.OpenRead(path))
                {
                    imagePart.FeedData(stream);
                }

                var (pxWidth, pxHeight) = ImageSizeReader.Read(path);
                const long maxWidthEmu = 5_486_400L; // 6 英寸

                long cx = Math.Max(pxWidth, 1) * 9525L;
                long cy = Math.Max(pxHeight, 1) * 9525L;

                if (cx > maxWidthEmu)
                {
                    cy = (long)((double)cy * maxWidthEmu / cx);
                    cx = maxWidthEmu;
                }

                var relationshipId = mainPart.GetIdOfPart(imagePart);
                _imageId++;

                var drawing = new Drawing(
                    new DW.Inline(
                        new DW.Extent { Cx = cx, Cy = cy },
                        new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                        new DW.DocProperties { Id = (uint)_imageId, Name = $"Picture {_imageId}" },
                        new DW.NonVisualGraphicFrameDrawingProperties(
                            new A.GraphicFrameLocks { NoChangeAspect = true }),
                        new A.Graphic(
                            new A.GraphicData(
                                new PIC.Picture(
                                    new PIC.NonVisualPictureProperties(
                                        new PIC.NonVisualDrawingProperties { Id = 0U, Name = "image" },
                                        new PIC.NonVisualPictureDrawingProperties()),
                                    new PIC.BlipFill(
                                        new A.Blip { Embed = relationshipId },
                                        new A.Stretch(new A.FillRectangle())),
                                    new PIC.ShapeProperties(
                                        new A.Transform2D(
                                            new A.Offset { X = 0L, Y = 0L },
                                            new A.Extents { Cx = cx, Cy = cy }),
                                        new A.PresetGeometry(new A.AdjustValueList())
                                        {
                                            Preset = A.ShapeTypeValues.Rectangle
                                        })))
                            {
                                Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture"
                            }))
                    {
                        DistanceFromTop = 0U,
                        DistanceFromBottom = 0U,
                        DistanceFromLeft = 0U,
                        DistanceFromRight = 0U
                    });

                paragraph.AppendChild(new Run(drawing));
            }
            catch (IOException)
            {
                paragraph.AppendChild(CreateRun($"[图片: {url}]", bold: false, italic: false, code: false));
            }
        }

        private string? ResolveImagePath(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return null;
            }

            if (url.StartsWith("file://", StringComparison.OrdinalIgnoreCase)
                && Uri.TryCreate(url, UriKind.Absolute, out var fileUri))
            {
                return fileUri.LocalPath;
            }

            if (Path.IsPathRooted(url))
            {
                return url;
            }

            var normalized = url.Replace('/', Path.DirectorySeparatorChar);

            var candidate = Path.Combine(baseDirectory, normalized);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            // 截图/粘贴的图片统一放在应用数据目录，便签关联了其他位置时兜底
            var dataCandidate = Path.Combine(Storage.AppPaths.Root, normalized);
            return File.Exists(dataCandidate) ? dataCandidate : null;
        }
    }
}
