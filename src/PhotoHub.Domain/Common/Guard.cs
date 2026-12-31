namespace PhotoHub.Domain.Common;

public static class Guard
{
    public static string AgainstNullOrWhiteSpace(string? value, string code, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(code, message);
        }

        return value.Trim();
    }

    public static string? NormalizeOptional(string? value, int maxLength, string code, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        AgainstMaxLength(trimmed, maxLength, code, message);
        return trimmed;
    }

    public static string AgainstMaxLength(string value, int maxLength, string code, string message)
    {
        if (value.Length > maxLength)
        {
            throw new DomainException(code, message);
        }

        return value;
    }

    public static string AgainstLengthOutOfRange(string value, int minLength, int maxLength, string code, string message)
    {
        if (value.Length < minLength || value.Length > maxLength)
        {
            throw new DomainException(code, message);
        }

        return value;
    }

    public static int AgainstNonPositive(int value, string code, string message)
    {
        if (value <= 0)
        {
            throw new DomainException(code, message);
        }

        return value;
    }

    public static int AgainstOutOfRange(int value, int min, int max, string code, string message)
    {
        if (value < min || value > max)
        {
            throw new DomainException(code, message);
        }

        return value;
    }

    public static double AgainstOutOfRange(double value, double min, double max, string code, string message)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < min || value > max)
        {
            throw new DomainException(code, message);
        }

        return value;
    }

    public static void AgainstSameId(int sourceId, int targetId, string code, string message)
    {
        if (sourceId == targetId)
        {
            throw new DomainException(code, message);
        }
    }

    public static TEnum AgainstInvalidEnum<TEnum>(TEnum value, string code, string message)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new DomainException(code, message);
        }

        return value;
    }
}
