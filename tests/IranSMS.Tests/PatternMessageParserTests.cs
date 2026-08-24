using IranSMS.Utilities;

namespace IranSMS.Tests;

public sealed class PatternMessageParserTests
{
    private static readonly string[] ExpectedMeliPayamakValues = { "Ali", "1405/04/19" };

    [Fact]
    public void ParsesStandardPattern()
    {
        const string value = "pattern:123456\nCode:481927\nName:Pedram";

        bool parsed = PatternMessageParser.TryParse(value, out string? code, out var parameters);

        Assert.True(parsed);
        Assert.Equal("123456", code);
        Assert.Collection(parameters,
            item => { Assert.Equal("Code", item.Name); Assert.Equal("481927", item.Value); },
            item => { Assert.Equal("Name", item.Name); Assert.Equal("Pedram", item.Value); });
    }

    [Fact]
    public void ParsesMeliPayamakLegacyPatternInOrder()
    {
        bool parsed = PatternMessageParser.TryParse("@99881@Ali;1405/04/19##shared", out string? code, out var parameters);

        Assert.True(parsed);
        Assert.Equal("99881", code);
        Assert.Equal(ExpectedMeliPayamakValues, parameters.Select(x => x.Value));
    }

    [Fact]
    public void ParsesKavenegarLegacyPattern()
    {
        bool parsed = PatternMessageParser.TryParse("template=login token=481927 token2=Pedram", out string? code, out var parameters);

        Assert.True(parsed);
        Assert.Equal("login", code);
        Assert.Equal(2, parameters.Count);
        Assert.Equal("token", parameters[0].Name);
        Assert.Equal("481927", parameters[0].Value);
    }
}
