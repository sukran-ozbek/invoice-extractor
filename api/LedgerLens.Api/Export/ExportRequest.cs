using LedgerLens.Api.Domain;

namespace LedgerLens.Api.Export;

public sealed record ExportRequest(List<ExportItem> Documents);

/// <summary>One approved document. FileName is only used as a label in the export.</summary>
public sealed record ExportItem(string? FileName, ExtractedDocument Document);
