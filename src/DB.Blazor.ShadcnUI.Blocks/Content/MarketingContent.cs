namespace DB.Blazor.ShadcnUI.Blocks;

/// <summary>
/// Content of the centered marketing hero (<see cref="Hero01Block"/>).
/// </summary>
/// <remarks>
/// The blocks ship their upstream demo copy as the default, so a block dropped on a page renders
/// exactly what the gallery shows until the content is edited. A page composition stores this
/// record as JSON and the builder edits it through the metadata in
/// <c>DB.Blazor.ShadcnUI.Builder</c>.
/// </remarks>
public sealed record HeroContent(
    string BadgeText,
    string BadgeIcon,
    string Title,
    string Description,
    string PrimaryLabel,
    string PrimaryIcon,
    string PrimaryHref,
    string SecondaryLabel,
    string SecondaryIcon,
    string SecondaryHref)
{
    /// <summary>The copy the upstream <c>twblocks</c> hero ships.</summary>
    public static HeroContent Default { get; } = new(
        BadgeText: "Read our launch article",
        BadgeIcon: "MoveRight",
        Title: "This is the start of something new",
        Description:
            "Managing a small business today is already tough. Avoid further complications by " +
            "ditching outdated, tedious trade methods. Our goal is to streamline SMB trade, making " +
            "it easier and faster than ever.",
        PrimaryLabel: "Jump on a call",
        PrimaryIcon: "PhoneCall",
        PrimaryHref: string.Empty,
        SecondaryLabel: "Sign up here",
        SecondaryIcon: "MoveRight",
        SecondaryHref: string.Empty);
}

/// <summary>
/// Content of the call-to-action banner (<see cref="Cta01Block"/>).
/// </summary>
public sealed record CallToActionContent(
    string BadgeText,
    string Title,
    string Description,
    string PrimaryLabel,
    string PrimaryIcon,
    string PrimaryHref,
    string SecondaryLabel,
    string SecondaryIcon,
    string SecondaryHref)
{
    /// <summary>The copy the upstream <c>twblocks</c> call to action ships.</summary>
    public static CallToActionContent Default { get; } = new(
        BadgeText: "Get started",
        Title: "Try our platform today!",
        Description:
            "Managing a small business today is already tough. Avoid further complications by " +
            "ditching outdated, tedious trade methods. Our goal is to streamline SMB trade, making " +
            "it easier and faster than ever.",
        PrimaryLabel: "Jump on a call",
        PrimaryIcon: "PhoneCall",
        PrimaryHref: string.Empty,
        SecondaryLabel: "Sign up here",
        SecondaryIcon: "MoveRight",
        SecondaryHref: string.Empty);
}

/// <summary>One bullet of a <see cref="FeatureContent"/> list.</summary>
/// <param name="Title">The bullet title.</param>
/// <param name="Description">The supporting line.</param>
public sealed record FeatureItem(string Title, string Description);

/// <summary>
/// Content of the split feature section (<see cref="Feature01Block"/>).
/// </summary>
public sealed record FeatureContent(
    string BadgeText,
    string Title,
    string Description,
    bool ShowMedia,
    IReadOnlyList<FeatureItem> Items)
{
    /// <summary>The copy the upstream <c>twblocks</c> feature ships.</summary>
    public static FeatureContent Default { get; } = new(
        BadgeText: "Platform",
        Title: "Something new!",
        Description: "Managing a small business today is already tough.",
        ShowMedia: true,
        Items:
        [
            new("Easy to use", "We've made it easy to use and understand."),
            new("Fast and reliable", "We've made it fast and reliable."),
            new("Beautiful and modern", "We've made it beautiful and modern."),
        ]);
}

/// <summary>One selling point of a <see cref="PricingPlan"/>.</summary>
/// <param name="Title">The point title.</param>
/// <param name="Description">The supporting line.</param>
public sealed record PricingFeature(string Title, string Description);

/// <summary>One column of <see cref="PricingContent"/>.</summary>
/// <param name="Name">The plan name.</param>
/// <param name="Price">The formatted price, prefix included (<c>$40</c>).</param>
/// <param name="Period">The line next to the price (<c>/ month</c>).</param>
/// <param name="Description">The line under the plan name.</param>
/// <param name="Features">The selling points.</param>
/// <param name="ActionLabel">The button text.</param>
/// <param name="ActionIcon">The button icon.</param>
/// <param name="ActionHref">The button link; empty renders a plain button.</param>
/// <param name="Highlighted">True renders the raised card and the primary button.</param>
public sealed record PricingPlan(
    string Name,
    string Price,
    string Period,
    string Description,
    IReadOnlyList<PricingFeature> Features,
    string ActionLabel,
    string ActionIcon,
    string ActionHref,
    bool Highlighted);

/// <summary>
/// Content of the three-column pricing section (<see cref="Pricing01Block"/>).
/// </summary>
public sealed record PricingContent(
    string BadgeText,
    string Title,
    string Description,
    IReadOnlyList<PricingPlan> Plans)
{
    /// <summary>The copy the upstream <c>twblocks</c> pricing ships.</summary>
    public static PricingContent Default { get; } = new(
        BadgeText: "Pricing",
        Title: "Prices that make sense!",
        Description: "Managing a small business today is already tough.",
        Plans:
        [
            Plan("Startup", "$40", "Sign up today", "MoveRight", highlighted: false),
            Plan("Growth", "$40", "Sign up today", "MoveRight", highlighted: true),
            Plan("Enterprise", "$40", "Book a meeting", "PhoneCall", highlighted: false),
        ]);

    private static PricingPlan Plan(string name, string price, string action, string icon, bool highlighted) => new(
        Name: name,
        Price: price,
        Period: "/ month",
        Description:
            "Our goal is to streamline SMB trade, making it easier and faster than ever for " +
            "everyone and everywhere.",
        Features:
        [
            new("Fast and reliable", "We've made it fast and reliable."),
            new("Fast and reliable", "We've made it fast and reliable."),
            new("Fast and reliable", "We've made it fast and reliable."),
        ],
        ActionLabel: action,
        ActionIcon: icon,
        ActionHref: string.Empty,
        Highlighted: highlighted);
}

/// <summary>One question of a <see cref="FaqContent"/> list.</summary>
/// <param name="Question">The summary line.</param>
/// <param name="Answer">The answer revealed by the accordion.</param>
public sealed record FaqItem(string Question, string Answer);

/// <summary>
/// Content of the two-column FAQ section (<see cref="Faq01Block"/>).
/// </summary>
public sealed record FaqContent(
    string BadgeText,
    string Title,
    string Description,
    string ActionLabel,
    string ActionIcon,
    string ActionHref,
    IReadOnlyList<FaqItem> Items)
{
    private const string Answer =
        "Managing a small business today is already tough. Avoid further complications by " +
        "ditching outdated, tedious trade methods. Our goal is to streamline SMB trade, making " +
        "it easier and faster than ever.";

    /// <summary>The copy the upstream <c>twblocks</c> FAQ ships: one repeated question, eight rows.</summary>
    public static FaqContent Default { get; } = new(
        BadgeText: "FAQ",
        Title: "This is the start of something new",
        Description:
            "Managing a small business today is already tough. Avoid further complications by " +
            "ditching outdated, tedious trade methods. Our goal is to streamline SMB trade, " +
            "making it easier and faster than ever.",
        ActionLabel: "Any questions? Reach out",
        ActionIcon: "PhoneCall",
        ActionHref: string.Empty,
        Items:
        [
            new("This is the start of something new", Answer),
            new("This is the start of something new", Answer),
            new("This is the start of something new", Answer),
            new("This is the start of something new", Answer),
            new("This is the start of something new", Answer),
            new("This is the start of something new", Answer),
            new("This is the start of something new", Answer),
            new("This is the start of something new", Answer),
        ]);
}

/// <summary>One link of a <see cref="FooterColumn"/> or of the legal row.</summary>
/// <param name="Title">The link text.</param>
/// <param name="Href">The link target.</param>
public sealed record FooterLink(string Title, string Href);

/// <summary>One navigation column of the footer.</summary>
/// <param name="Title">The column heading, itself a link.</param>
/// <param name="Href">The heading target.</param>
/// <param name="Links">The links under the heading.</param>
public sealed record FooterColumn(string Title, string Href, IReadOnlyList<FooterLink> Links);

/// <summary>
/// Content of the inverted footer (<see cref="Footer01Block"/>).
/// </summary>
public sealed record FooterContent(
    string Brand,
    string Tagline,
    IReadOnlyList<string> AddressLines,
    IReadOnlyList<FooterLink> LegalLinks,
    IReadOnlyList<FooterColumn> Columns)
{
    /// <summary>The copy the upstream <c>twblocks</c> footer ships.</summary>
    public static FooterContent Default { get; } = new(
        Brand: "TWBlocks\u2122",
        Tagline: "Managing a small business today is already tough.",
        AddressLines: ["1 Tailwind Way", "Menlo Park", "CA 94025"],
        LegalLinks:
        [
            new("Terms of service", "/"),
            new("Privacy Policy", "/"),
        ],
        Columns:
        [
            new("Home", "/", []),
            new("Product", "/",
            [
                new("Reports", "/reports"),
                new("Statistics", "/statistics"),
                new("Dashboards", "/dashboards"),
                new("Recordings", "/recordings"),
            ]),
            new("Company", "/",
            [
                new("About us", "/about"),
                new("Fundraising", "/fundraising"),
                new("Investors", "/investors"),
                new("Contact us", "/contact"),
            ]),
        ]);
}
