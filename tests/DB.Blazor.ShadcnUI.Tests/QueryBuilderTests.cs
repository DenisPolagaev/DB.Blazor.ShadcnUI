using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the data-driven <see cref="QueryBuilder{TItem}"/> contract: the render tree, field/operator
/// coercion, nested groups, negation, depth limits, the SQL preview and the clone-on-edit model.
/// </summary>
public class QueryBuilderTests : BunitContext
{
    private static readonly QueryField[] Fields =
    [
        new() { Id = "title", Label = "Title", Type = QueryFieldType.Text },
        new()
        {
            Id = "status",
            Label = "Status",
            Type = QueryFieldType.Select,
            Values =
            [
                new() { Label = "Todo", Value = "todo" },
                new() { Label = "In progress", Value = "in-progress" },
                new() { Label = "Done", Value = "done" },
            ],
        },
        new() { Id = "estimate", Label = "Estimate", Type = QueryFieldType.Number },
        new() { Id = "dueDate", Label = "Due date", Type = QueryFieldType.Date, Column = "due_date" },
        new() { Id = "archived", Label = "Archived", Type = QueryFieldType.Boolean },
    ];

    private static QueryGroup CreateQuery(params QueryNode[] rules) => new()
    {
        Id = "root",
        LogicalOperator = QueryLogicalOperator.And,
        Rules = [.. rules],
    };

    private static QueryRule Rule(
        string id,
        string field,
        QueryOperator @operator,
        string? value = null,
        string? value2 = null,
        IReadOnlyList<string>? values = null) => new()
        {
            Id = id,
            FieldId = field,
            Operator = @operator,
            Value = value,
            Value2 = value2,
            Values = values,
        };

    private IRenderedComponent<QueryBuilder<string>> RenderQuery(
        QueryGroup query,
        Action<QueryGroup>? changed = null,
        int maxDepth = 2,
        bool allowGroups = true,
        bool showNot = true,
        bool sqlPreview = false,
        IReadOnlyList<QueryField>? fields = null)
    {
        return Render<QueryBuilder<string>>(p => p
            .Add(x => x.Fields, fields ?? (IReadOnlyList<QueryField>)Fields)
            .Add(x => x.Value, query)
            .Add(x => x.ValueChanged, value => { changed?.Invoke(value); })
            .Add(x => x.MaxDepth, maxDepth)
            .Add(x => x.AllowGroups, allowGroups)
            .Add(x => x.ShowNot, showNot)
            .Add(x => x.SqlPreview, sqlPreview));
    }

    [Fact]
    public void QueryBuilder_UncontrolledStartsWithOneRuleForTheFirstField()
    {
        var cut = Render<QueryBuilder<string>>(parameters => parameters
            .Add(x => x.Fields, Fields));

        Assert.Single(cut.FindAll("[data-slot='query-builder-rule']"));
        Assert.Equal("title", cut.Find("[data-slot='query-builder-field']").GetAttribute("value"));
        Assert.Equal("contains", cut.Find("[data-slot='query-builder-operator'] option").TextContent.Trim());
    }

    [Fact]
    public void QueryBuilder_RendersTheRootAndTypedRuleRow()
    {
        var cut = RenderQuery(CreateQuery(
            Rule("status", "status", QueryOperator.Eq, "todo"),
            Rule("estimate", "estimate", QueryOperator.Gte, "5")));

        var root = cut.Find("[data-slot='query-builder']");
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("Query builder", root.GetAttribute("aria-label"));

        var rules = cut.FindAll("[data-slot='query-builder-rule']");
        Assert.Equal(2, rules.Count);
        Assert.Equal("status", rules[0].GetAttribute("data-field"));
        Assert.Equal("eq", rules[0].GetAttribute("data-operator"));
        Assert.Equal("todo", cut.Find("[data-slot='query-builder-value']").GetAttribute("value"));
        Assert.Equal("Estimate", cut.FindAll("[data-slot='query-builder-field'] option")[2].TextContent.Trim());
    }

    [Fact]
    public void QueryBuilder_OperatorPickerListsTheOperatorsOfEachType()
    {
        var cut = RenderQuery(CreateQuery(Rule("title", "title", QueryOperator.ILike, "kickflip")));

        var options = cut.FindAll("[data-slot='query-builder-operator'] option");
        Assert.Equal(6, options.Count);
        Assert.Equal("contains", options[0].TextContent.Trim());
        Assert.Equal("is not empty", options[^1].TextContent.Trim());

        cut.Find("[data-slot='query-builder-field']").Change("dueDate");

        var dateOptions = cut.FindAll("[data-slot='query-builder-operator'] option");
        Assert.Contains(dateOptions, option => option.TextContent.Trim() == "is before");
        Assert.Contains(dateOptions, option => option.TextContent.Trim() == "is between");
    }

    [Fact]
    public void QueryBuilder_AddRuleAppendsAndRaisesValueChanged()
    {
        QueryGroup? changed = null;
        var cut = RenderQuery(CreateQuery(Rule("title", "title", QueryOperator.ILike, "a")), value => changed = value);

        cut.Find("[data-slot='query-builder-add-rule']").Click();

        Assert.Equal(2, cut.FindAll("[data-slot='query-builder-rule']").Count);
        Assert.NotNull(changed);
        Assert.Equal(2, changed!.Rules.Count);
    }

    [Fact]
    public void QueryBuilder_AddGroupCreatesANestedGroupWithItsOwnRuleAndRemoveAction()
    {
        QueryGroup? changed = null;
        var cut = RenderQuery(CreateQuery(Rule("title", "title", QueryOperator.ILike, "a")), value => changed = value);

        cut.Find("[data-slot='query-builder-add-group']").Click();

        var nested = cut.Find("[data-slot='query-builder-group'][data-depth='1']");
        Assert.NotNull(nested);
        Assert.Single(cut.FindAll("[data-slot='query-builder-group'][data-depth='1'] [aria-label='Remove group']"));
        Assert.Empty(cut.FindAll("[data-slot='query-builder-group'][data-depth='0'] > [data-slot='query-builder-group-header'] [aria-label='Remove group']"));
        Assert.Equal(2, cut.FindAll("[data-slot='query-builder-rule']").Count);
        Assert.IsType<QueryGroup>(changed!.Rules[1]);
    }

    [Fact]
    public void QueryBuilder_MaxDepthStopsTheAddGroupAction()
    {
        var cut = RenderQuery(CreateQuery(Rule("title", "title", QueryOperator.ILike, "a")), maxDepth: 1);

        cut.Find("[data-slot='query-builder-add-group']").Click();

        var nested = cut.Find("[data-slot='query-builder-group'][data-depth='1']");
        Assert.Empty(nested.QuerySelectorAll("[data-slot='query-builder-add-group']"));
        Assert.Equal(2, cut.FindAll("[data-slot='query-builder-rule']").Count);
    }

    [Fact]
    public void QueryBuilder_AllowGroupsFalseHidesTheAddGroupAction()
    {
        var cut = RenderQuery(CreateQuery(Rule("title", "title", QueryOperator.ILike, "a")), allowGroups: false);

        Assert.Empty(cut.FindAll("[data-slot='query-builder-add-group']"));
        Assert.Single(cut.FindAll("[data-slot='query-builder-add-rule']"));
    }

    [Fact]
    public void QueryBuilder_CombinatorToggleUpdatesTheConnectorsAndTheGroupState()
    {
        QueryGroup? changed = null;
        var cut = RenderQuery(
            CreateQuery(
                Rule("title", "title", QueryOperator.ILike, "a"),
                Rule("estimate", "estimate", QueryOperator.Gte, "5")),
            value => changed = value);

        cut.Find("[data-slot='query-builder-combinator']").Change("or");

        Assert.Equal("or", cut.Find("[data-slot='query-builder-group']").GetAttribute("data-combinator"));
        Assert.Equal("Or", cut.Find("[data-slot='query-builder-connector']").TextContent.Trim());
        Assert.Equal(QueryLogicalOperator.Or, changed!.LogicalOperator);
    }

    [Fact]
    public void QueryBuilder_NegateTogglesTheGroupAndCanBeHidden()
    {
        QueryGroup? changed = null;
        var cut = RenderQuery(CreateQuery(Rule("title", "title", QueryOperator.ILike, "a")), value => changed = value);

        var negate = cut.Find("[data-slot='query-builder-negate']");
        Assert.Equal("false", negate.GetAttribute("aria-pressed"));

        negate.Click();

        Assert.True(changed!.IsNegated);
        Assert.Equal(string.Empty, cut.Find("[data-slot='query-builder-group']").GetAttribute("data-not"));
        Assert.Equal("true", cut.Find("[data-slot='query-builder-negate']").GetAttribute("aria-pressed"));

        var hidden = RenderQuery(CreateQuery(Rule("title", "title", QueryOperator.ILike, "a")), showNot: false);
        Assert.Empty(hidden.FindAll("[data-slot='query-builder-negate']"));
    }

    [Fact]
    public void QueryBuilder_ChangingTheFieldResetsTheOperatorAndValue()
    {
        QueryGroup? changed = null;
        var cut = RenderQuery(CreateQuery(Rule("status", "status", QueryOperator.Eq, "todo")), value => changed = value);

        cut.Find("[data-slot='query-builder-field']").Change("estimate");

        var rule = changed!.Rules[0];
        Assert.IsType<QueryRule>(rule);
        var typed = (QueryRule)rule;
        Assert.Equal("estimate", typed.FieldId);
        Assert.Equal(QueryOperator.Eq, typed.Operator);
        Assert.Equal(string.Empty, typed.Value);
        Assert.Equal("eq", cut.Find("[data-slot='query-builder-rule']").GetAttribute("data-operator"));
        Assert.Equal(string.Empty, cut.Find("[data-slot='query-builder-value']").GetAttribute("value"));
    }

    [Fact]
    public void QueryBuilder_BetweenOperatorRendersTwoBoundsAndStoresBoth()
    {
        QueryGroup? changed = null;
        var cut = RenderQuery(CreateQuery(Rule("estimate", "estimate", QueryOperator.Eq, "3")), value => changed = value);

        cut.Find("[data-slot='query-builder-operator']").Change("isBetween");

        cut.Find("[data-slot='query-builder-value']").Input(new ChangeEventArgs { Value = "3" });
        cut.Find("[data-slot='query-builder-value-2']").Input(new ChangeEventArgs { Value = "8" });

        var typed = (QueryRule)changed!.Rules[0];
        Assert.Equal(QueryOperator.IsBetween, typed.Operator);
        Assert.Equal("3", typed.Value);
        Assert.Equal("8", typed.Value2);
    }

    [Fact]
    public void QueryBuilder_ListOperatorKeepsMultipleSelectedValues()
    {
        QueryGroup? changed = null;
        var cut = RenderQuery(
            CreateQuery(Rule("status", "status", QueryOperator.InArray, values: ["todo"])),
            value => changed = value);

        var list = cut.Find("[data-slot='query-builder-value-list']");
        Assert.Equal("todo", list.QuerySelector("option[selected]")!.GetAttribute("value"));

        list.Change(new ChangeEventArgs { Value = new[] { "todo", "done" } });

        var typed = (QueryRule)changed!.Rules[0];
        Assert.Equal(["todo", "done"], typed.Values);
    }

    [Fact]
    public void QueryBuilder_RemoveRuleDeletesTheNode()
    {
        QueryGroup? changed = null;
        var cut = RenderQuery(
            CreateQuery(
                Rule("title", "title", QueryOperator.ILike, "a"),
                Rule("estimate", "estimate", QueryOperator.Gte, "5")),
            value => changed = value);

        cut.FindAll("[data-slot='query-builder-remove']")[0].Click();

        Assert.Single(cut.FindAll("[data-slot='query-builder-rule']"));
        Assert.Single(changed!.Rules);
        Assert.Equal("estimate", ((QueryRule)changed.Rules[0]).FieldId);
    }

    [Fact]
    public void QueryBuilder_DisabledDisablesEveryAction()
    {
        var cut = Render<QueryBuilder<string>>(p => p
            .Add(x => x.Fields, Fields)
            .Add(x => x.Value, CreateQuery(Rule("title", "title", QueryOperator.ILike, "a")))
            .Add(x => x.Disabled, true));

        Assert.Equal("true", cut.Find("[data-slot='query-builder']").GetAttribute("aria-disabled"));
        Assert.All(cut.FindAll("select"), select => Assert.True(select.HasAttribute("disabled")));
        Assert.All(cut.FindAll("input"), input => Assert.True(input.HasAttribute("disabled")));
        Assert.All(cut.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));
    }

    [Fact]
    public void QueryBuilder_SqlPreviewShowsTheWhereClauseAndParameters()
    {
        var cut = RenderQuery(
            CreateQuery(
                Rule("status", "status", QueryOperator.Eq, "todo"),
                Rule("estimate", "estimate", QueryOperator.Gte, "5")),
            sqlPreview: true);

        var sql = cut.Find("[data-slot='query-builder-sql-code']").TextContent.Trim();
        Assert.Equal("WHERE \"status\" = $1 AND \"estimate\" >= $2", sql);
        Assert.Equal("Postgres", cut.Find("[data-slot='query-builder-sql-dialect']").TextContent.Trim());
        Assert.Contains("todo", cut.Find("[data-slot='query-builder-sql-parameters']").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void QueryBuilderSql_FormatsNestedNegatedGroupsAndDialects()
    {
        var query = new QueryGroup
        {
            Id = "root",
            LogicalOperator = QueryLogicalOperator.And,
            Rules =
            [
                Rule("status", "status", QueryOperator.InArray, values: ["todo", "done"]),
                new QueryGroup
                {
                    Id = "excluded",
                    LogicalOperator = QueryLogicalOperator.Or,
                    IsNegated = true,
                    Rules =
                    [
                        Rule("due", "dueDate", QueryOperator.IsEmpty),
                        Rule("title", "title", QueryOperator.ILike, "wip"),
                    ],
                },
            ],
        };

        var postgres = QueryBuilderSql.Format(query, Fields);
        Assert.Contains("\"status\" IN ($1, $2)", postgres.Sql, StringComparison.Ordinal);
        Assert.Contains("NOT (\"due_date\" IS NULL OR \"title\" ILIKE $3 ESCAPE '!')", postgres.Sql, StringComparison.Ordinal);
        Assert.Equal(["todo", "done", "%wip%"], postgres.Parameters);

        var mysql = QueryBuilderSql.Format(query, Fields, QuerySqlDialect.MySql);
        Assert.Contains("`status` IN (?, ?)", mysql.Sql, StringComparison.Ordinal);
        Assert.DoesNotContain("$", mysql.Sql, StringComparison.Ordinal);

        var sqlite = QueryBuilderSql.Format(query, Fields, QuerySqlDialect.Sqlite);
        Assert.Contains("LOWER(\"title\") LIKE LOWER(?)", sqlite.Sql, StringComparison.Ordinal);
    }

    [Fact]
    public void QueryBuilder_CloneAndDefaultsDoNotMutateTheSource()
    {
        var source = CreateQuery(Rule("status", "status", QueryOperator.Eq, "todo"));
        var clone = (QueryGroup)source.Clone();
        ((QueryRule)clone.Rules[0]).Value = "done";

        Assert.Equal("todo", ((QueryRule)source.Rules[0]).Value);

        var text = new QueryField { Id = "title", Label = "Title", Type = QueryFieldType.Text };
        Assert.Equal(QueryOperator.ILike, QueryBuilderDefaults.CreateRule(text).Operator);

        var boolean = new QueryField { Id = "archived", Label = "Archived", Type = QueryFieldType.Boolean };
        Assert.Equal("true", QueryBuilderDefaults.CreateRule(boolean).Value);

        var estimate = new QueryField { Id = "estimate", Label = "Estimate", Type = QueryFieldType.Number };
        var between = new QueryRule { FieldId = "estimate", Operator = QueryOperator.IsBetween };
        QueryBuilderDefaults.ApplyDefaultValue(between, estimate);
        Assert.Equal(string.Empty, between.Value);
        Assert.Equal(string.Empty, between.Value2);
        Assert.False(QueryBuilderDefaults.IsRuleActive(between, estimate));

        between.Value = "3";
        Assert.True(QueryBuilderDefaults.IsRuleActive(between, estimate));
        Assert.Equal("is between", QueryBuilderDefaults.OperatorLabel(QueryOperator.IsBetween));
        Assert.Equal("is before", QueryBuilderDefaults.OperatorLabel(QueryOperator.Lt, QueryFieldType.Date));
    }

    [Fact]
    public void QueryBuilder_AsyncLookupLoadsSelectValuesOnce()
    {
        var calls = 0;
        var owner = new QueryField
        {
            Id = "owner",
            Label = "Owner",
            Type = QueryFieldType.Select,
            Lookup = _ =>
            {
                calls++;
                return Task.FromResult<IReadOnlyList<QueryFieldOption>>(
                [
                    new() { Label = "Ada", Value = "ada" },
                    new() { Label = "Grace", Value = "grace" },
                ]);
            },
        };

        var cut = RenderQuery(
            CreateQuery(Rule("owner", "owner", QueryOperator.Eq)),
            fields: [owner]);

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("[data-slot='query-builder-value'] option").Count));
        Assert.Equal(1, calls);
        Assert.Equal("Ada", cut.FindAll("[data-slot='query-builder-value'] option")[1].TextContent.Trim());
    }

    [Fact]
    public void QueryBuilder_ChangingTheLogicalOperatorRaisesANewTree()
    {
        QueryGroup? changed = null;
        var cut = RenderQuery(
            CreateQuery(
                Rule("title", "title", QueryOperator.ILike, "a"),
                Rule("status", "status", QueryOperator.Eq, "todo")),
            value => changed = value);

        cut.Find("[data-slot='query-builder-combinator']").Change("or");

        Assert.NotNull(changed);
        Assert.NotSame(cut.Instance.Value, changed);
        Assert.Equal(QueryLogicalOperator.Or, changed!.LogicalOperator);
    }
}
