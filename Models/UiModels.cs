namespace Ordella_deliverable2.Models;

/// <summary>Model for the shared _EmptyState partial.</summary>
public sealed record EmptyStateModel(string Icon, string Title, string Text, string? ActionUrl = null, string? ActionText = null);

/// <summary>Model for the shared _ImageUpload partial.</summary>
public sealed record ImageUploadField(string Name, string Label, string? CurrentUrl, long MaxBytes, string? RemoveName = null, bool Wide = false, string? Hint = null, string Aspect = "square");
