using System.Security.Cryptography;
using System.Text.RegularExpressions;
using SuccessInvoice.Domain.Enums;
using SuccessInvoice.DTOs.Templates;

namespace SuccessInvoice.Services.Interfaces;

public interface INumberingRuleEngine
{
    (bool IsValid, string? ErrorMessage) ValidatePattern(NumberingRuleDto rule);
    string GetResetKey(SequenceResetFrequency frequency, DateOnly date);
    (string InvoiceNumber, int NextSequenceNumber, string? NewResetKey) GenerateNext(
        NumberingRuleDto rule,
        int currentSequenceNumber,
        string? lastResetKey,
        DateOnly issueDate,
        string? customerCode);
    string Preview(
        NumberingRuleDto rule,
        int? sampleSequence,
        string? sampleCustomerCode,
        DateOnly? sampleDate);
}

public sealed partial class NumberingRuleEngine : INumberingRuleEngine
{
    private const string RandomAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    [GeneratedRegex(@"\{([A-Z_]+)(?::(\d+))?\}", RegexOptions.Compiled)]
    private static partial Regex TokenRegex();

    [GeneratedRegex(@"^[A-Za-z0-9\-_/.{}\: ]+$", RegexOptions.Compiled)]
    private static partial Regex AllowedCharsRegex();

    public (bool IsValid, string? ErrorMessage) ValidatePattern(NumberingRuleDto rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Pattern))
            return (false, "Invoice numbering pattern is required.");

        if (rule.Pattern.Length > 80)
            return (false, "Invoice numbering pattern cannot exceed 80 characters.");

        if (!AllowedCharsRegex().IsMatch(rule.Pattern))
            return (false, "Pattern contains unsupported characters. Use letters, digits, '-', '_', '/', '.', and tokens like {YYYY}, {MM}, {DD}, {SEQ:4}, {CUST_CODE}, {RAND:4}.");

        if (rule.SequenceStart < 1)
            return (false, "Sequence start must be at least 1.");

        if (rule.SequenceStep < 1 || rule.SequenceStep > 100)
            return (false, "Sequence step must be between 1 and 100.");

        var matches = TokenRegex().Matches(rule.Pattern);
        var hasDynamicToken = false;
        foreach (Match match in matches)
        {
            var tokenName = match.Groups[1].Value;
            var arg = match.Groups[2].Success ? int.Parse(match.Groups[2].Value) : (int?)null;

            switch (tokenName)
            {
                case "YYYY":
                case "YY":
                case "MM":
                case "DD":
                case "CUST_CODE":
                    break;
                case "SEQ":
                    hasDynamicToken = true;
                    if (arg.HasValue && (arg.Value < 1 || arg.Value > 10))
                        return (false, "{SEQ:n} padding length must be between 1 and 10.");
                    break;
                case "RAND":
                    hasDynamicToken = true;
                    if (arg.HasValue && (arg.Value < 2 || arg.Value > 12))
                        return (false, "{RAND:n} length must be between 2 and 12.");
                    break;
                default:
                    return (false, $"Unsupported numbering token '{{{tokenName}}}'.");
            }
        }

        if (!hasDynamicToken && !rule.AllowManualOverride)
        {
            return (false, "Pattern must include a {SEQ} or {RAND} token (or enable manual override) so generated invoice numbers remain unique.");
        }

        return (true, null);
    }

    public string GetResetKey(SequenceResetFrequency frequency, DateOnly date) => frequency switch
    {
        SequenceResetFrequency.Yearly => date.ToString("yyyy"),
        SequenceResetFrequency.Monthly => date.ToString("yyyy-MM"),
        SequenceResetFrequency.Daily => date.ToString("yyyy-MM-dd"),
        _ => "NEVER"
    };

    public (string InvoiceNumber, int NextSequenceNumber, string? NewResetKey) GenerateNext(
        NumberingRuleDto rule,
        int currentSequenceNumber,
        string? lastResetKey,
        DateOnly issueDate,
        string? customerCode)
    {
        var resetKey = GetResetKey(rule.ResetFrequency, issueDate);
        var effectiveSeq = currentSequenceNumber;

        if (rule.ResetFrequency != SequenceResetFrequency.Never &&
            !string.Equals(lastResetKey, resetKey, StringComparison.Ordinal))
        {
            effectiveSeq = Math.Max(1, rule.SequenceStart);
        }
        else if (effectiveSeq < rule.SequenceStart)
        {
            effectiveSeq = rule.SequenceStart;
        }

        var invoiceNumber = Format(rule.Pattern, effectiveSeq, issueDate, customerCode);
        var nextSequence = effectiveSeq + Math.Max(1, rule.SequenceStep);

        return (invoiceNumber, nextSequence, resetKey);
    }

    public string Preview(
        NumberingRuleDto rule,
        int? sampleSequence,
        string? sampleCustomerCode,
        DateOnly? sampleDate)
    {
        var date = sampleDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var seq = sampleSequence ?? Math.Max(1, rule.SequenceStart);
        var cust = string.IsNullOrWhiteSpace(sampleCustomerCode) ? "CUST001" : sampleCustomerCode.Trim();
        return Format(rule.Pattern, seq, date, cust);
    }

    private static string Format(string pattern, int sequence, DateOnly date, string? customerCode)
    {
        var sanitizedCustomer = string.IsNullOrWhiteSpace(customerCode)
            ? "CUST"
            : Regex.Replace(customerCode.Trim().ToUpperInvariant(), @"[^A-Z0-9\-_]", string.Empty);

        return TokenRegex().Replace(pattern, match =>
        {
            var tokenName = match.Groups[1].Value;
            var arg = match.Groups[2].Success ? int.Parse(match.Groups[2].Value) : (int?)null;

            return tokenName switch
            {
                "YYYY" => date.ToString("yyyy"),
                "YY" => date.ToString("yy"),
                "MM" => date.ToString("MM"),
                "DD" => date.ToString("dd"),
                "CUST_CODE" => sanitizedCustomer,
                "SEQ" => sequence.ToString().PadLeft(arg ?? 4, '0'),
                "RAND" => GenerateRandomCode(arg ?? 4),
                _ => match.Value
            };
        }).Trim();
    }

    private static string GenerateRandomCode(int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = RandomAlphabet[RandomNumberGenerator.GetInt32(RandomAlphabet.Length)];
        }
        return new string(chars);
    }
}

