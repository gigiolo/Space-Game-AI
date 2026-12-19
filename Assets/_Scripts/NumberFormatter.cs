using System.Globalization;
using BreakInfinity;

/// <summary>
/// Utility centralizzata per la formattazione dei numeri secondo la nomenclatura di Egg, Inc.
/// (da K = 10^3 fino a tT = 10^93, con notazione scientifica oltre 999tT).
/// </summary>
public static class NumberFormatter
{
    private static readonly string[] Suffixes =
    {
        "",   // 10^0
        "K",  // 10^3  Thousand
        "M",  // 10^6  Million
        "B",  // 10^9  Billion
        "T",  // 10^12 Trillion
        "q",  // 10^15 Quadrillion
        "Q",  // 10^18 Quintillion
        "s",  // 10^21 Sextillion
        "S",  // 10^24 Septillion
        "o",  // 10^27 Octillion
        "N",  // 10^30 Nonillion
        "d",  // 10^33 Decillion
        "U",  // 10^36 Undecillion
        "D",  // 10^39 Duodecillion
        "Td", // 10^42 Tredecillion
        "qd", // 10^45 Quattuordecillion
        "Qd", // 10^48 Quindecillion
        "sd", // 10^51 Sexdecillion
        "Sd", // 10^54 Septendecillion
        "Od", // 10^57 Octodecillion
        "Nd", // 10^60 Novemdecillion
        "V",  // 10^63 Vigintillion
        "uV", // 10^66 Unvigintillion
        "dV", // 10^69 Duovigintillion
        "tV", // 10^72 Tresvigintillion
        "qV", // 10^75 Quattuorvigintillion
        "QV", // 10^78 Quinvigintillion
        "sV", // 10^81 Sesvigintillion
        "SV", // 10^84 Septenvigintillion
        "OV", // 10^87 Octovigintillion
        "NV", // 10^90 Novemvigintillion
        "tT"  // 10^93 Trigintillion
    };

    private static readonly string[] SuffixNamesIT =
    {
        "",                 // 10^0
        "Mila",             // 10^3
        "Milioni",          // 10^6
        "Miliardi",         // 10^9
        "Trilioni",         // 10^12
        "Quadrilioni",      // 10^15
        "Quintilioni",      // 10^18
        "Sestilioni",       // 10^21
        "Settilioni",       // 10^24
        "Ottilioni",        // 10^27
        "Nonilioni",        // 10^30
        "Decilioni",        // 10^33
        "Undecilioni",      // 10^36
        "Duodecilioni",     // 10^39
        "Tredecilioni",     // 10^42
        "Quattuordecilioni",// 10^45
        "Quindecilioni",    // 10^48
        "Sedecilioni",      // 10^51
        "Settendecilioni",  // 10^54
        "Ottodecilioni",    // 10^57
        "Novemdecilioni",   // 10^60
        "Vigintilioni",     // 10^63
        "Unvigintilioni",   // 10^66
        "Duovigintilioni",  // 10^69
        "Trevigintilioni",  // 10^72
        "Quattuorvigintilioni", // 10^75
        "Quinvigintilioni", // 10^78
        "Sesvigintilioni",  // 10^81
        "Settemvigintilioni", // 10^84
        "Ottovigintilioni", // 10^87
        "Novemvigintilioni",// 10^90
        "Trigintilioni"     // 10^93
    };

    /// <summary>
    /// Formatta un BigDouble usando i suffissi di Egg, Inc. a 3 cifre significative.
    /// Passare <paramref name="decimals"/> = 0 per forzare interi sotto 1000 (es. Iridio Puro).
    /// </summary>
    public static string Format(BigDouble number, int decimals = 2)
    {
        if (BigDouble.IsNaN(number) || BigDouble.IsInfinity(number) || number <= 0)
        {
            return "0";
        }

        if (number < 1)
        {
            if (decimals == 0)
            {
                return number.ToString("F0", CultureInfo.InvariantCulture);
            }

            return number < 0.01
                ? number.ToString("F3", CultureInfo.InvariantCulture)
                : number.ToString("F2", CultureInfo.InvariantCulture);
        }

        if (number < 999.5 - 1e-9)
        {
            if (decimals == 0 || number == BigDouble.Floor(number))
            {
                return number.ToString("F0", CultureInfo.InvariantCulture);
            }

            return FormatThreeDigits(number.ToDouble());
        }

        if (TryResolveTier(number, out int tier, out double scaled))
        {
            return FormatThreeDigits(scaled) + Suffixes[tier];
        }

        if (number.Mantissa >= 9.995 - 1e-11)
        {
            return $"1.00e{number.Exponent + 1}";
        }

        return $"{number.Mantissa.ToString("F2", CultureInfo.InvariantCulture)}e{number.Exponent}";
    }

    /// <summary>
    /// Restituisce il nome esteso dell'ordine di grandezza in Scala Corta italianizzata
    /// (coerente 1:1 con i suffissi M, B, T, ..., Td, ..., V, ..., tT) a partire da <paramref name="minTier"/>.
    /// </summary>
    public static string GetOrderNameIT(BigDouble number, int minTier = 2)
    {
        if (BigDouble.IsNaN(number) || BigDouble.IsInfinity(number) || number < 999.5 - 1e-9)
        {
            return string.Empty;
        }

        if (TryResolveTier(number, out int tier, out _) && tier >= minTier && tier < SuffixNamesIT.Length)
        {
            return SuffixNamesIT[tier];
        }

        return string.Empty;
    }

    private static bool TryResolveTier(BigDouble number, out int tier, out double scaled)
    {
        long exponent = number.Exponent;
        long tierLong = exponent / 3;

        if (tierLong >= 0 && tierLong < Suffixes.Length)
        {
            tier = (int)tierLong;
            int rem = (int)(exponent % 3);
            scaled = number.Mantissa;
            if (rem == 1) scaled *= 10.0;
            else if (rem == 2) scaled *= 100.0;

            if (scaled >= 999.5 - 1e-9)
            {
                scaled /= 1000.0;
                tier++;
            }

            if (tier < Suffixes.Length)
            {
                return true;
            }
        }

        tier = 0;
        scaled = 0.0;
        return false;
    }

    /// <summary>
    /// Formatta un valore double in [0, 999.5) con esattamente 3 cifre significative.
    /// </summary>
    public static string FormatThreeDigits(double val)
    {
        if (val < 9.995 - 1e-11)
        {
            return val.ToString("F2", CultureInfo.InvariantCulture);
        }

        if (val < 99.95 - 1e-10)
        {
            return val.ToString("F1", CultureInfo.InvariantCulture);
        }

        return val.ToString("F0", CultureInfo.InvariantCulture);
    }
}
