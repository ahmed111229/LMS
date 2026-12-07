namespace LMS.Helpers
{
    /// <summary>
    /// Prevents CSV/Excel formula injection: user-controlled text beginning with
    /// = + - @ (or control characters) is stored as a literal string.
    /// </summary>
    public static class ExcelSanitizer
    {
        public static string Safe(string? value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;

            var trimmed = value.TrimStart('\t', '\r', '\n', ' ');
            if (trimmed.Length > 0 && (trimmed[0] == '=' || trimmed[0] == '+' ||
                                       trimmed[0] == '-' || trimmed[0] == '@' ||
                                       trimmed[0] == '\t' || trimmed[0] == '\r'))
                return "'" + value;

            return value;
        }
    }
}
