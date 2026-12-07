using Dalamud.Bindings.ImGui;
using Markdig;
using Markdig.Helpers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Text;

namespace NOTED.Helpers
{
    /// <summary>
    /// Renders note text as Markdown into the ImGui overlay.
    /// </summary>
    internal static class MarkdownRenderer
    {
        private const float kHeadingScaleH1 = 1.5f;
        private const float kHeadingScaleH2 = 1.35f;
        private const float kHeadingScaleH3 = 1.2f;
        private const float kHeadingScaleH4 = 1.1f;
        private const float kHeadingScaleH5 = 1.05f;

        private const float kQuoteBarOffset = 4.0f;
        private const float kQuoteBarThickness = 2.0f;
        private const float kFauxBoldOffsetFactor = 0.045f;
        private const float kStrikeOffsetFactor = 0.55f;

        private static readonly Vector4 kHeadingColor = new(0.55f, 0.78f, 1.00f, 1.00f);
        private static readonly Vector4 kCodeColor = new(1.00f, 0.72f, 0.45f, 1.00f);
        private static readonly Vector4 kQuoteColor = new(0.62f, 0.62f, 0.62f, 1.00f);
        private static readonly Vector4 kItalicColor = new(0.72f, 0.85f, 0.95f, 1.00f);
        private static readonly Vector4 kLinkColor = new(0.45f, 0.70f, 1.00f, 1.00f);
        private static readonly Vector4 kLinkHoverColor = new(0.70f, 0.87f, 1.00f, 1.00f);

        private static readonly MarkdownPipeline kPipeline = new MarkdownPipelineBuilder().UseEmphasisExtras().Build();

        private enum RunKind
        {
            Normal,
            Strong,
            Italic,
            Strike,
            Code,
            Link,
        }

        private readonly struct Run
        {
            public readonly string Text;
            public readonly RunKind Kind;
            public readonly string? Url;

            public Run(string text, RunKind kind, string? url)
            {
                Text = text;
                Kind = kind;
                Url = url;
            }
        }

        private static string? _cachedSource;
        private static MarkdownDocument? _cachedDocument;
        private static bool _linkClicked;

        /// <summary>
        /// Draws the Markdown source at the current cursor position.
        /// </summary>
        /// <returns>True if a link was clicked this frame.</returns>
        public static bool Draw(string source)
        {
            _linkClicked = false;

            ImGui.PushTextWrapPos(ImGui.GetContentRegionMax().X);
            try
            {
                MarkdownDocument? document = GetDocument(source);
                if (document != null)
                {
                    DrawBlocks(document);
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger.Error("MarkdownRenderer draw failed: " + ex.Message);
                ImGui.TextUnformatted(source);
            }
            finally
            {
                ImGui.PopTextWrapPos();
            }

            return _linkClicked;
        }

        private static MarkdownDocument? GetDocument(string source)
        {
            try
            {
                if (_cachedDocument != null && string.Equals(_cachedSource, source, StringComparison.Ordinal))
                {
                    return _cachedDocument;
                }

                MarkdownDocument document = Markdown.Parse(source, kPipeline);
                _cachedSource = source;
                _cachedDocument = document;
                return document;
            }
            catch (Exception ex)
            {
                Plugin.Logger.Error("MarkdownRenderer parse failed: " + ex.Message);
                return null;
            }
        }

        private static void DrawBlocks(MarkdownDocument document)
        {
            if (TryDrawFastPath(document))
            {
                return;
            }

            foreach (Block block in document)
            {
                DrawBlock(block);
            }
        }

        private static bool TryDrawFastPath(MarkdownDocument document)
        {
            foreach (Block block in document)
            {
                if (block is not ParagraphBlock { Inline: ContainerInline inline } || !IsPlainInline(inline))
                {
                    return false;
                }
            }

            List<string> paragraphs = new();
            foreach (Block block in document)
            {
                ParagraphBlock paragraph = (ParagraphBlock)block;
                paragraphs.Add(FlattenPlainText(paragraph.Inline!));
            }

            ImGui.TextUnformatted(string.Join("\n\n", paragraphs));
            return true;
        }

        private static bool IsPlainInline(ContainerInline container)
        {
            foreach (Inline inline in container)
            {
                if (inline is not (LiteralInline or LineBreakInline))
                {
                    return false;
                }
            }

            return true;
        }

        private static string FlattenPlainText(ContainerInline container)
        {
            StringBuilder builder = new();
            AppendPlainText(container, builder);
            return builder.ToString();
        }

        private static void AppendPlainText(Inline inline, StringBuilder builder)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    builder.Append(literal.Content.ToString());
                    break;
                case LineBreakInline:
                    builder.Append('\n');
                    break;
                case CodeInline code:
                    builder.Append(code.Content);
                    break;
                case HtmlInline or HtmlEntityInline:
                    break;
                case ContainerInline container:
                    foreach (Inline child in container)
                    {
                        AppendPlainText(child, builder);
                    }
                    break;
            }
        }

        private static void DrawBlock(Block block)
        {
            switch (block)
            {
                case HeadingBlock heading:
                    DrawHeading(heading);
                    break;
                case ParagraphBlock paragraph:
                    if (paragraph.Inline != null)
                    {
                        DrawInlines(paragraph.Inline);
                    }
                    break;
                case CodeBlock code:
                    DrawCodeBlock(code);
                    break;
                case QuoteBlock quote:
                    DrawQuoteBlock(quote);
                    break;
                case ListBlock list:
                    DrawListBlock(list);
                    break;
                case ThematicBreakBlock:
                    ImGui.Separator();
                    break;
                // HtmlBlock and any other block type is skipped.
            }
        }

        private static void DrawHeading(HeadingBlock heading)
        {
            float scale = heading.Level switch
            {
                1 => kHeadingScaleH1,
                2 => kHeadingScaleH2,
                3 => kHeadingScaleH3,
                4 => kHeadingScaleH4,
                _ => kHeadingScaleH5,
            };

            ImGui.PushStyleColor(ImGuiCol.Text, kHeadingColor);
            ImGui.SetWindowFontScale(scale);
            try
            {
                string text = heading.Inline != null ? FlattenPlainText(heading.Inline) : string.Empty;
                ImGui.TextUnformatted(text);
            }
            finally
            {
                ImGui.SetWindowFontScale(1.0f);
                ImGui.PopStyleColor();
            }
        }

        private static void DrawCodeBlock(CodeBlock code)
        {
            StringLine[]? lines = code.Lines.Lines;
            if (lines == null || lines.Length == 0)
            {
                return;
            }

            ImGui.PushStyleColor(ImGuiCol.Text, kCodeColor);
            ImGui.Indent();
            try
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    ImGui.TextUnformatted(lines[i].Slice.ToString());
                }
            }
            finally
            {
                ImGui.Unindent();
                ImGui.PopStyleColor();
            }
        }

        private static void DrawQuoteBlock(QuoteBlock quote)
        {
            Vector2 start = ImGui.GetCursorScreenPos();

            ImGui.PushStyleColor(ImGuiCol.Text, kQuoteColor);
            ImGui.Indent();
            try
            {
                foreach (Block child in quote)
                {
                    DrawBlock(child);
                }
            }
            finally
            {
                ImGui.Unindent();
                ImGui.PopStyleColor();
            }

            Vector2 end = ImGui.GetCursorScreenPos();
            if (end.Y > start.Y)
            {
                ImGui.GetWindowDrawList().AddLine(
                    new Vector2(start.X - kQuoteBarOffset, start.Y),
                    new Vector2(start.X - kQuoteBarOffset, end.Y),
                    ImGui.GetColorU32(kQuoteColor),
                    kQuoteBarThickness);
            }
        }

        private static void DrawListBlock(ListBlock list)
        {
            ImGui.Indent();
            try
            {
                int index = 0;
                foreach (Block item in list)
                {
                    if (item is not ListItemBlock listItem)
                    {
                        continue;
                    }

                    if (list.IsOrdered)
                    {
                        index++;
                        ImGui.Text($"{index}.");
                    }
                    else
                    {
                        ImGui.Bullet();
                    }

                    ImGui.SameLine();

                    foreach (Block child in listItem)
                    {
                        DrawBlock(child);
                    }
                }
            }
            finally
            {
                ImGui.Unindent();
            }
        }

        private static void DrawInlines(ContainerInline container)
        {
            List<Run> runs = new();
            FlattenInlines(container, runs, null, RunKind.Normal);
            DrawRuns(runs);
        }

        private static void FlattenInlines(Inline inline, List<Run> runs, string? url, RunKind kind)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    AddRun(runs, literal.Content.ToString(), kind, url);
                    break;
                case LineBreakInline:
                    AddRun(runs, "\n", kind, url);
                    break;
                case CodeInline code:
                    AddRun(runs, code.Content, RunKind.Code, url);
                    break;
                case EmphasisInline emphasis:
                    RunKind emphasisKind = emphasis.DelimiterChar switch
                    {
                        '~' when emphasis.DelimiterCount >= 2 => RunKind.Strike,
                        '*' or '_' when emphasis.DelimiterCount >= 2 => RunKind.Strong,
                        '*' or '_' => RunKind.Italic,
                        _ => RunKind.Normal,
                    };

                    // Emphasis inside a link keeps the link styling.
                    if (kind == RunKind.Link)
                    {
                        emphasisKind = RunKind.Link;
                    }

                    foreach (Inline child in emphasis)
                    {
                        FlattenInlines(child, runs, url, emphasisKind);
                    }
                    break;
                case LinkInline link:
                    string? linkUrl = link.Url;
                    foreach (Inline child in link)
                    {
                        FlattenInlines(child, runs, linkUrl, RunKind.Link);
                    }
                    break;
                case HtmlInline or HtmlEntityInline:
                    break;
                case ContainerInline container:
                    foreach (Inline child in container)
                    {
                        FlattenInlines(child, runs, url, kind);
                    }
                    break;
            }
        }

        private static void AddRun(List<Run> runs, string text, RunKind kind, string? url)
        {
            if (text.Length == 0)
            {
                return;
            }

            runs.Add(new Run(text, kind, url));
        }

        private static void DrawRuns(List<Run> runs)
        {
            Vector2 origin = ImGui.GetCursorScreenPos();
            float maxX = ImGui.GetContentRegionMax().X;
            float fontSize = ImGui.GetFontSize();
            float lineHeight = fontSize + ImGui.GetStyle().ItemSpacing.Y;

            ImGui.PushTextWrapPos(float.MaxValue);
            float x = origin.X;
            float y = origin.Y;
            try
            {
                foreach (Run run in runs)
                {
                    DrawRun(run, ref x, ref y, origin, maxX, lineHeight, fontSize);
                }
            }
            finally
            {
                ImGui.PopTextWrapPos();
            }

            ImGui.SetCursorScreenPos(new Vector2(origin.X, y + lineHeight));
        }

        private static void DrawRun(Run run, ref float x, ref float y, Vector2 origin, float maxX, float lineHeight, float fontSize)
        {
            string[] lines = run.Text.Split('\n');
            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                if (lineIndex > 0)
                {
                    y += lineHeight;
                    x = origin.X;
                }

                string line = lines[lineIndex];
                int start = 0;
                while (start < line.Length)
                {
                    int end = start;
                    while (end < line.Length && line[end] != ' ')
                    {
                        end++;
                    }
                    while (end < line.Length && line[end] == ' ')
                    {
                        end++;
                    }

                    string token = line.Substring(start, end - start);
                    float tokenWidth = ImGui.CalcTextSize(token).X;

                    if (x + tokenWidth > maxX && x > origin.X)
                    {
                        y += lineHeight;
                        x = origin.X;
                    }

                    DrawToken(token, tokenWidth, run, x, y, lineHeight, fontSize);

                    x += tokenWidth;
                    start = end;
                }
            }
        }

        private static void DrawToken(string token, float tokenWidth, Run run, float x, float y, float lineHeight, float fontSize)
        {
            ImDrawListPtr drawList = ImGui.GetWindowDrawList();
            Vector2 pos = new(x, y);
            bool isLink = !string.IsNullOrEmpty(run.Url);

            uint color = isLink ? ImGui.GetColorU32(kLinkColor) : GetRunTextColor(run.Kind);
            drawList.AddText(pos, color, token);

            if (run.Kind == RunKind.Strong)
            {
                drawList.AddText(new Vector2(pos.X + fontSize * kFauxBoldOffsetFactor, pos.Y), color, token);
            }

            if (run.Kind == RunKind.Strike)
            {
                float strikeY = y + fontSize * kStrikeOffsetFactor;
                drawList.AddLine(new Vector2(x, strikeY), new Vector2(x + tokenWidth, strikeY), color, 1.0f);
            }

            ImGui.Dummy(new Vector2(tokenWidth, lineHeight));

            if (isLink && ImGui.IsItemHovered())
            {
                drawList.AddText(pos, ImGui.GetColorU32(kLinkHoverColor), token);
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            }

            if (isLink && ImGui.IsItemClicked(ImGuiMouseButton.Left))
            {
                OpenUrl(run.Url);
                _linkClicked = true;
            }
        }

        private static uint GetRunTextColor(RunKind kind)
        {
            return kind switch
            {
                RunKind.Italic => ImGui.GetColorU32(kItalicColor),
                RunKind.Code => ImGui.GetColorU32(kCodeColor),
                RunKind.Link => ImGui.GetColorU32(kLinkColor),
                _ => ImGui.GetColorU32(ImGuiCol.Text),
            };
        }

        private static void OpenUrl(string? url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return;
            }

            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                && !url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Plugin.Logger.Error("MarkdownRenderer OpenUrl failed: " + ex.Message);
            }
        }
    }
}