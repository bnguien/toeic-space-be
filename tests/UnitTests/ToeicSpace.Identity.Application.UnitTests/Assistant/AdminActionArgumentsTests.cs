using System.Text.Json.Nodes;
using ToeicSpace.Identity.API.Assistant.Actions;

namespace ToeicSpace.Identity.Application.UnitTests.Assistant;

/// <summary>Parameters arrive the way an admin types them.</summary>
public sealed class AdminActionArgumentsTests
{
    private static readonly AdminActionDefinition Action = new("test.action", "Thử", AdminActionTier.Light, "", [new("value", "giá trị")], "");

    [Theory]
    [InlineData("500000", 500_000)]
    [InlineData("500.000đ", 500_000)]
    [InlineData("1.500.000", 1_500_000)]
    [InlineData("500k", 500_000)]
    [InlineData("1,5tr", 1_500_000)]
    [InlineData("1.200k", 1_200_000)]
    [InlineData("2 triệu", 2_000_000)]
    [InlineData("1tr5", 1_500_000)]
    [InlineData("1tr250", 1_250_000)]
    [InlineData("1tr2 đồng", 1_200_000)]
    [InlineData("1tr200k", 1_200_000)]
    [InlineData("1 triệu rưỡi", 1_500_000)]
    [InlineData("2 củ", 2_000_000)]
    [InlineData("0", 0)]
    public void Money_is_read_in_dong(string typed, int expected) => Of(typed).Money("value").Should().Be(expected);

    [Theory]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("1,2345k")]
    [InlineData("1,5tr5")]
    [InlineData("99999999999")]
    public void Nonsense_money_is_refused(string typed)
        => FluentActions.Invoking(() => Of(typed).Money("value")).Should().Throw<AdminActionException>();

    [Theory]
    [InlineData("2027-01-05")]
    [InlineData("05/01/2027")]
    [InlineData("5/1/2027")]
    [InlineData("5-1-2027")]
    public void Dates_are_day_first(string typed) => Of(typed).Date("value").Should().Be(new DateOnly(2027, 1, 5));

    [Theory]
    [InlineData("19:30", 19, 30)]
    [InlineData("19h30", 19, 30)]
    [InlineData("19h", 19, 0)]
    [InlineData("7:05", 7, 5)]
    public void Times_accept_the_vietnamese_form(string typed, int hour, int minute)
        => Of(typed).Time("value").Should().Be(new TimeOnly(hour, minute));

    [Theory]
    [InlineData("cùng giờ")]
    [InlineData("giờ cũ")]
    [InlineData("giữ nguyên")]
    public void Keeping_the_time_is_not_a_time(string typed)
        => Of(typed).Time("value").Should().BeNull();

    [Fact]
    public void Lists_split_on_commas_lines_and_va()
        => Of("An, Bình và Chi\nDũng, an").List("value").Should().Equal("An", "Bình", "Chi", "Dũng");

    [Fact]
    public void Json_numbers_and_arrays_are_accepted()
    {
        Of(JsonValue.Create(20)).Percent("value").Should().Be(20);
        Of(new JsonArray("A", "B")).List("value").Should().Equal("A", "B");
    }

    [Fact]
    public void Unknown_parameters_are_refused()
        => FluentActions.Invoking(() => AdminActionArguments.Parse(Action, new JsonObject { ["role"] = "Admin" }))
            .Should().Throw<AdminActionException>().WithMessage("*role*");

    [Fact]
    public void Vietnam_midnight_is_17h_utc_the_day_before()
        => AdminActionArguments.ToUtc(new DateOnly(2027, 1, 5), TimeOnly.MinValue).Should().Be(new DateTime(2027, 1, 4, 17, 0, 0, DateTimeKind.Utc));

    private static AdminActionArguments Of(JsonNode value) => AdminActionArguments.Parse(Action, new JsonObject { ["value"] = value });
}
