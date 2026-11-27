namespace DB.Blazor.ShadcnUI.Demo.Client.Docs;

/// <summary>The row type of the data-table examples (the payments table from the shadcn docs).</summary>
public sealed record PaymentRow(string Id, int Amount, string Status, string Email);
