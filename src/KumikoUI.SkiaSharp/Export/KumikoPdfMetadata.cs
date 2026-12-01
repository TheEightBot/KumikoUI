namespace KumikoUI.SkiaSharp.Export;

/// <summary>The document properties a PDF export writes into the file's information dictionary.</summary>
public sealed record KumikoPdfMetadata
{
    /// <summary>The document title, or <see langword="null"/> (default) for none. Also what <c>{title}</c> stands for in a page header or footer.</summary>
    public string? Title { get; init; }

    /// <summary>The author, or <see langword="null"/> (default) for none.</summary>
    public string? Author { get; init; }

    /// <summary>The subject, or <see langword="null"/> (default) for none.</summary>
    public string? Subject { get; init; }

    /// <summary>The keywords, or <see langword="null"/> (default) for none.</summary>
    public string? Keywords { get; init; }

    /// <summary>The application that created the content, or <see langword="null"/> (default) for none.</summary>
    public string? Creator { get; init; }

    /// <summary>The creation date, or <see langword="null"/> (default) to leave it out.</summary>
    public DateTimeOffset? Created { get; init; }

    /// <summary>The modification date, or <see langword="null"/> (default) to leave it out.</summary>
    public DateTimeOffset? Modified { get; init; }
}
