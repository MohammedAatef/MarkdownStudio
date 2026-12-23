using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Extensions.DefinitionLists;
using Markdig.Extensions.Tables;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using MarkdownStudio.Core.Text;

namespace MarkdownStudio.Core.Rendering;

/// <summary>
/// Converts Markdown to HTML (GitHub-flavoured + math, diagrams, alerts, emoji, footnotes…).
/// In <see cref="TextDirection.Auto"/> mode every text block receives <c>dir="auto"</c> so that Arabic and
/// English paragraphs inside the same document are each laid out in their own direction.
/// Thread-safe: a single instance can be shared and used from background threads.
/// </summary>
public sealed class MarkdownRenderer
{
    private readonly MarkdownPipeline _pipeline;

    public MarkdownRenderer()
    {
        _pipeline = new MarkdownPipelineBuilder()
            .UseAlertBlocks()
            .UseAbbreviations()
            .UseAutoIdentifiers(AutoIdentifierOptions.GitHub) // keeps Arabic letters in heading ids → working TOC links
            .UseCitations()
            .UseCustomContainers()
            .UseDefinitionLists()
            .UseEmphasisExtras()
            .UseFigures()
            .UseFooters()
            .UseFootnotes()
            .UseGridTables()
            .UseMathematics()
            .UseMediaLinks()
            .UsePipeTables()
            .UseListExtras()
            .UseTaskLists()
            .UseDiagrams()
            .UseAutoLinks()
            .UseEmojiAndSmiley(enableSmileys: false)
            .UseYamlFrontMatter()
            .UseGenericAttributes() // must be last
            .Build();
    }

    public string RenderBody(string? markdown, TextDirection direction)
    {
        MarkdownDocument document = Markdown.Parse(markdown ?? string.Empty, _pipeline);
        if (direction == TextDirection.Auto)
        {
            ApplyAutoDirection(document);
        }

        using var writer = new StringWriter();
        var renderer = new HtmlRenderer(writer);
        _pipeline.Setup(renderer);
        renderer.Render(document);
        writer.Flush();
        return writer.ToString();
    }

    private static void ApplyAutoDirection(MarkdownDocument document)
    {
        foreach (Block block in document.Descendants<Block>())
        {
            switch (block)
            {
                case HeadingBlock:
                case ParagraphBlock:
                case QuoteBlock:
                case ListBlock:
                case ListItemBlock:
                case Table:
                case DefinitionList:
                    block.GetAttributes().AddPropertyIfNotExist("dir", "auto");
                    break;
            }
        }
    }
}
