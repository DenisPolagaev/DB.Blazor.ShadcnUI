namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The card network detected from a card number (or set explicitly on the input).</summary>
public enum CreditCardBrand
{
    /// <summary>No network recognised yet.</summary>
    Unknown,

    /// <summary>Visa (prefix <c>4</c>).</summary>
    Visa,

    /// <summary>Mastercard (prefixes <c>51–55</c> and <c>2221–2720</c>).</summary>
    Mastercard,

    /// <summary>American Express (prefixes <c>34</c> and <c>37</c>, 15 digits).</summary>
    AmericanExpress,

    /// <summary>Discover (prefixes <c>6011</c>, <c>65</c>, <c>644–649</c> and <c>622126–622925</c>).</summary>
    Discover,

    /// <summary>JCB (prefixes <c>3528–3589</c>).</summary>
    Jcb,

    /// <summary>Diners Club (prefixes <c>300–305</c>, <c>36</c> and <c>38</c>, 14 digits).</summary>
    DinersClub,

    /// <summary>UnionPay (prefix <c>62</c>).</summary>
    UnionPay,

    /// <summary>Maestro (the <c>50</c>, <c>56–69</c> prefix family).</summary>
    Maestro,
}

/// <summary>A complete credit-card value captured by <see cref="CreditCardInput"/>.</summary>
/// <remarks>
/// The record is a plain data carrier: every property is optional, so a host can bind it to a
/// normal form model and let the component fill the parts the user typed. <see cref="Brand"/> is
/// the effective network at the time the value was emitted (an explicit
/// <see cref="CreditCardInput.Brand"/> override wins over detection).
/// </remarks>
public sealed record CreditCardValue
{
    /// <summary>The formatted card number (groups separated by spaces).</summary>
    public string? Number { get; init; }

    /// <summary>The expiry as <c>MM/YY</c>.</summary>
    public string? Expiry { get; init; }

    /// <summary>The card security code.</summary>
    public string? Cvc { get; init; }

    /// <summary>The cardholder name.</summary>
    public string? Name { get; init; }

    /// <summary>The effective card network.</summary>
    public CreditCardBrand Brand { get; init; }

    /// <summary>The last four digits of <see cref="Number"/>, or <c>null</c> when empty.</summary>
    public string? Last4
    {
        get
        {
            var digits = CreditCardInput.DigitsOnly(Number);
            return digits.Length >= 4 ? digits[^4..] : null;
        }
    }

    /// <summary>True when <see cref="CreditCardInput.ValidateValue"/> reports no errors.</summary>
    public bool IsValid => CreditCardInput.ValidateValue(this).Count == 0;
}
