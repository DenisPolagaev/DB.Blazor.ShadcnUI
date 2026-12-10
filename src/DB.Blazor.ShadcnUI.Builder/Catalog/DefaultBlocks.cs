using DB.Blazor.ShadcnUI.Blocks;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>
/// The catalog the builder ships: the blocks that accept their content as a parameter.
/// </summary>
/// <remarks>
/// Adding a block is one entry here. Keep <c>BlockProperty.Name</c> equal to the record property
/// name: the defaults are the block's own <c>Default</c> instance, so the palette, the canvas and
/// the block can never disagree about what the starting copy is.
/// </remarks>
public static class DefaultBlocks
{
    /// <summary>Builds the shipped descriptors.</summary>
    public static IReadOnlyList<BlockDescriptor> Create() =>
    [
        new BlockDescriptor("hero-01", "Hero, centered", BlockGroups.Marketing, typeof(Hero01Block))
        {
            Description = "A small badge, a large headline, a paragraph and two calls to action.",
            Tags = ["hero", "header", "landing", "headline", "cta"],
            Properties =
            [
                BlockProperty.Group(
                    "Content",
                    "Hero content",
                    [
                        BlockProperty.Text("BadgeText", "Badge label"),
                        BlockProperty.Text("BadgeIcon", "Badge icon", "lucide name"),
                        BlockProperty.Text("Title", "Headline"),
                        BlockProperty.Multiline("Description", "Description"),
                        BlockProperty.Text("PrimaryLabel", "Primary button"),
                        BlockProperty.Text("PrimaryIcon", "Primary icon", "lucide name"),
                        BlockProperty.Url("PrimaryHref", "Primary link"),
                        BlockProperty.Text("SecondaryLabel", "Secondary button"),
                        BlockProperty.Text("SecondaryIcon", "Secondary icon", "lucide name"),
                        BlockProperty.Url("SecondaryHref", "Secondary link"),
                    ],
                    HeroContent.Default),
            ],
        },
        new BlockDescriptor("cta-01", "Call to action", BlockGroups.Marketing, typeof(Cta01Block))
        {
            Description = "A muted banner with a badge, a headline and two buttons.",
            Tags = ["cta", "banner", "conversion", "landing"],
            Properties =
            [
                BlockProperty.Group(
                    "Content",
                    "Banner content",
                    [
                        BlockProperty.Text("BadgeText", "Badge label"),
                        BlockProperty.Text("Title", "Headline"),
                        BlockProperty.Multiline("Description", "Description"),
                        BlockProperty.Text("PrimaryLabel", "Primary button"),
                        BlockProperty.Text("PrimaryIcon", "Primary icon", "lucide name"),
                        BlockProperty.Url("PrimaryHref", "Primary link"),
                        BlockProperty.Text("SecondaryLabel", "Secondary button"),
                        BlockProperty.Text("SecondaryIcon", "Secondary icon", "lucide name"),
                        BlockProperty.Url("SecondaryHref", "Secondary link"),
                    ],
                    CallToActionContent.Default),
            ],
        },
        new BlockDescriptor("feature-01", "Feature, split", BlockGroups.Marketing, typeof(Feature01Block))
        {
            Description = "Copy and a bullet list on the left, a media placeholder on the right.",
            Tags = ["feature", "benefits", "bullets", "landing"],
            Properties =
            [
                BlockProperty.Group(
                    "Content",
                    "Feature content",
                    [
                        BlockProperty.Text("BadgeText", "Badge label"),
                        BlockProperty.Text("Title", "Headline"),
                        BlockProperty.Multiline("Description", "Description"),
                        BlockProperty.Boolean("ShowMedia", "Show the media placeholder", true),
                        BlockProperty.Collection(
                            "Items",
                            "Bullets",
                            [
                                BlockProperty.Text("Title", "Title"),
                                BlockProperty.Multiline("Description", "Description"),
                            ],
                            FeatureContent.Default.Items),
                    ],
                    FeatureContent.Default),
            ],
        },
        new BlockDescriptor("pricing-01", "Pricing, three plans", BlockGroups.Marketing, typeof(Pricing01Block))
        {
            Description = "Three plan cards, one highlighted, each with its own selling points.",
            Tags = ["pricing", "plans", "tiers", "landing"],
            Properties =
            [
                BlockProperty.Group(
                    "Content",
                    "Pricing content",
                    [
                        BlockProperty.Text("BadgeText", "Badge label"),
                        BlockProperty.Text("Title", "Headline"),
                        BlockProperty.Multiline("Description", "Description"),
                        BlockProperty.Collection(
                            "Plans",
                            "Plans",
                            [
                                BlockProperty.Text("Name", "Plan name"),
                                BlockProperty.Text("Price", "Price"),
                                BlockProperty.Text("Period", "Price period"),
                                BlockProperty.Multiline("Description", "Description"),
                                BlockProperty.Collection(
                                    "Features",
                                    "Selling points",
                                    [
                                        BlockProperty.Text("Title", "Title"),
                                        BlockProperty.Multiline("Description", "Description"),
                                    ],
                                    PricingContent.Default.Plans[0].Features),
                                BlockProperty.Text("ActionLabel", "Button label"),
                                BlockProperty.Text("ActionIcon", "Button icon", "lucide name"),
                                BlockProperty.Url("ActionHref", "Button link"),
                                BlockProperty.Boolean("Highlighted", "Highlight this plan"),
                            ],
                            PricingContent.Default.Plans),
                    ],
                    PricingContent.Default),
            ],
        },
        new BlockDescriptor("faq-01", "FAQ, two columns", BlockGroups.Marketing, typeof(Faq01Block))
        {
            Description = "An intro with a call to action next to an accordion of questions.",
            Tags = ["faq", "questions", "accordion", "support"],
            Properties =
            [
                BlockProperty.Group(
                    "Content",
                    "FAQ content",
                    [
                        BlockProperty.Text("BadgeText", "Badge label"),
                        BlockProperty.Text("Title", "Headline"),
                        BlockProperty.Multiline("Description", "Description"),
                        BlockProperty.Text("ActionLabel", "Button label"),
                        BlockProperty.Text("ActionIcon", "Button icon", "lucide name"),
                        BlockProperty.Url("ActionHref", "Button link"),
                        BlockProperty.Collection(
                            "Items",
                            "Questions",
                            [
                                BlockProperty.Text("Question", "Question"),
                                BlockProperty.Multiline("Answer", "Answer"),
                            ],
                            FaqContent.Default.Items),
                    ],
                    FaqContent.Default),
            ],
        },
        new BlockDescriptor("footer-01", "Footer, inverted", BlockGroups.Marketing, typeof(Footer01Block))
        {
            Description = "Brand, address and legal links on the left, navigation columns on the right.",
            Tags = ["footer", "navigation", "legal", "contact"],
            Properties =
            [
                BlockProperty.Group(
                    "Content",
                    "Footer content",
                    [
                        BlockProperty.Text("Brand", "Brand"),
                        BlockProperty.Multiline("Tagline", "Tagline"),
                        BlockProperty.Lines("AddressLines", "Address lines"),
                        BlockProperty.Collection(
                            "LegalLinks",
                            "Legal links",
                            [
                                BlockProperty.Text("Title", "Title"),
                                BlockProperty.Url("Href", "Link"),
                            ],
                            FooterContent.Default.LegalLinks),
                        BlockProperty.Collection(
                            "Columns",
                            "Navigation columns",
                            [
                                BlockProperty.Text("Title", "Column title"),
                                BlockProperty.Url("Href", "Column link"),
                                BlockProperty.Collection(
                                    "Links",
                                    "Links",
                                    [
                                        BlockProperty.Text("Title", "Title"),
                                        BlockProperty.Url("Href", "Link"),
                                    ],
                                    FooterContent.Default.Columns[1].Links),
                            ],
                            FooterContent.Default.Columns),
                    ],
                    FooterContent.Default),
            ],
        },
        new BlockDescriptor("metrics-01", "Metrics strip", BlockGroups.Application, typeof(Metrics01Block))
        {
            Description = "Four figures in one card, with a coloured change indicator.",
            Tags = ["metrics", "stats", "dashboard", "kpi", "numbers"],
            Properties =
            [
                BlockProperty.Group(
                    "Content",
                    "Metrics",
                    [
                        BlockProperty.Collection(
                            "Items",
                            "Figures",
                            [
                                BlockProperty.Text("Name", "Label"),
                                BlockProperty.Text("Value", "Value"),
                                BlockProperty.Text("Change", "Change"),
                                BlockProperty.Boolean("Positive", "Positive change"),
                            ],
                            MetricsContent.Default.Items),
                    ],
                    MetricsContent.Default),
            ],
        },
    ];
}
