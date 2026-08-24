using IranSMS.Utilities;

namespace IranSMS.Tests;

public sealed class IranianPhoneNumberTests
{
    [Theory]
    [InlineData("09121234567", "09121234567")]
    [InlineData("9121234567", "09121234567")]
    [InlineData("+989121234567", "09121234567")]
    [InlineData("00989121234567", "09121234567")]
    [InlineData("۰۹۱۲۱۲۳۴۵۶۷", "09121234567")]
    public void NormalizesLocalNumbers(string input, string expected)
    {
        Assert.True(IranianPhoneNumber.TryNormalizeLocal(input, out string? normalized));
        Assert.Equal(expected, normalized);
    }

    [Fact]
    public void RejectsInvalidIranianMobile()
    {
        Assert.False(IranianPhoneNumber.TryNormalizeLocal("02112345678", out _));
    }
}
