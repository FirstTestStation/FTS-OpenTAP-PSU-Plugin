using System;

public static class ScpiHelper
{
    public static bool ValuesMatch(string expected, string actual, double tolerance)
    {
        if (string.IsNullOrWhiteSpace(expected) || string.IsNullOrWhiteSpace(actual))
            return string.Equals(expected?.Trim(), actual?.Trim(), StringComparison.OrdinalIgnoreCase);

        string expStr = expected.Trim();
        string actStrFull = actual.Trim();

        // Extract first field ONLY for numeric comparison
        string actFirst = ExtractFirstField(actStrFull);
        string expFirst = ExtractFirstField(expStr);

        // Try numeric parsing
        bool isExpNum = double.TryParse(expFirst, System.Globalization.NumberStyles.Any,
                                       System.Globalization.CultureInfo.InvariantCulture, out double expVal);

        bool isActNum = double.TryParse(actFirst, System.Globalization.NumberStyles.Any,
                                       System.Globalization.CultureInfo.InvariantCulture, out double actVal);

        // Handle INF
        if (!isExpNum && expFirst.Equals("INF", StringComparison.OrdinalIgnoreCase))
        {
            expVal = 9.9e37;
            isExpNum = true;
        }

        // --- CASE A: Numeric comparison ---
        if (isExpNum && isActNum)
        {
            if (expVal >= 9.9e37 && actVal >= 9.9e37)
                return true;

            double delta = Math.Abs(expVal) > 1e-10
                ? Math.Abs(expVal) * tolerance
                : tolerance;

            return Math.Abs(expVal - actVal) <= delta;
        }

        // --- CASE B: STRING comparison ---
        // Use FULL response here (critical fix)
        return actStrFull.Contains(expStr, StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractFirstField(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return input;

        var parts = input.Split(new[] { ',' }, 2);
        return parts[0].Trim();
    }
}