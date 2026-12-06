using SuccessInvoice.Domain.Enums;
using SuccessInvoice.DTOs.Templates;
using SuccessInvoice.Services.Interfaces;
using Xunit;

namespace SuccessInvoice.Tests;

public sealed class NumberingRuleEngineTests
{
    private readonly NumberingRuleEngine _engine = new();

    [Fact]
    public void ValidatePattern_ValidCustomRule_ReturnsTrue()
    {
        var rule = new NumberingRuleDto("SI/{YYYY}/{MM}/{CUST_CODE}-{SEQ:4}", 1, 1, SequenceResetFrequency.Monthly, false);
        var (isValid, error) = _engine.ValidatePattern(rule);
        Assert.True(isValid);
        Assert.Null(error);
    }

    [Fact]
    public void ValidatePattern_MissingDynamicTokenWithoutManualOverride_ReturnsFalse()
    {
        var rule = new NumberingRuleDto("STATIC-INV-{YYYY}", 1, 1, SequenceResetFrequency.Never, false);
        var (isValid, error) = _engine.ValidatePattern(rule);
        Assert.False(isValid);
        Assert.NotNull(error);
    }

    [Fact]
    public void ValidatePattern_UnsupportedToken_ReturnsFalse()
    {
        var rule = new NumberingRuleDto("INV-{UNKNOWN}-{SEQ:3}", 1, 1, SequenceResetFrequency.Never, false);
        var (isValid, error) = _engine.ValidatePattern(rule);
        Assert.False(isValid);
        Assert.Contains("UNKNOWN", error);
    }

    [Fact]
    public void GenerateNext_MonthlyReset_ResetsSequenceWhenMonthChanges()
    {
        var rule = new NumberingRuleDto("INV-{YYYY}{MM}-{SEQ:3}", SequenceStart: 10, SequenceStep: 2, ResetFrequency: SequenceResetFrequency.Monthly);

        var (firstNum, nextSeq1, resetKey1) = _engine.GenerateNext(rule, 15, "2026-11", new DateOnly(2026, 12, 1), "CUST01");

        Assert.Equal("INV-202612-010", firstNum);
        Assert.Equal(12, nextSeq1);
        Assert.Equal("2026-12", resetKey1);

        var (secondNum, nextSeq2, resetKey2) = _engine.GenerateNext(rule, nextSeq1, resetKey1, new DateOnly(2026, 12, 15), "CUST01");
        Assert.Equal("INV-202612-012", secondNum);
        Assert.Equal(14, nextSeq2);
        Assert.Equal("2026-12", resetKey2);
    }

    [Fact]
    public void Preview_ReplacesCustomerCodeAndDateTokens()
    {
        var rule = new NumberingRuleDto("BILL/{YY}/{DD}/{CUST_CODE}/{SEQ:5}", 1, 1, SequenceResetFrequency.Yearly);
        var preview = _engine.Preview(rule, 42, "acme-01", new DateOnly(2026, 12, 5));
        Assert.Equal("BILL/26/05/ACME-01/00042", preview);
    }
}

