using System;

public static class BigNumberExtension
{
    private static readonly string[] suffixes = {
        "", "K", "M", "B", "T", "aa", "ab", "ac", "ad", "ae", "af",
        "ag", "ah", "ai", "aj", "ak", "al", "am", "an", "ao", "ap",
        "aq", "ar", "as", "at", "au", "av", "aw", "ax", "ay", "az",
        "ba", "bb", "bc", "bd", "be", "bf","bg", "bh", "bi","bk", "bl", "bm",
        "bn", "bo", "bp","bq", "br", "bs","bt", "bu", "bv","bw", "bx", "by", "bz"
    };

    public const string DecimalFormat = "0.##"; // số chẵn không có phần lẻ (95), có phần lẻ thì làm tròn tối đa 2 chữ số (95.5, 1.25)

    // số gọn có hậu tố K, M, B...: 95 -> "95", 95.456 -> "95.46", 1500 -> "1.5K", 1234567 -> "1.23M"; phần lẻ làm tròn tối đa decimalPlaces chữ số, không hiện số 0 thừa
    public static string ToReadableString(this double number, int decimalPlaces = 2)
    {
        string format = decimalPlaces > 0 ? "0." + new string('#', decimalPlaces) : "0";
        if (Math.Round(Math.Abs(number), decimalPlaces) < 1000) return Math.Round(number, decimalPlaces).ToString(format);

        double abs = Math.Abs(number);
        int suffixIndex = (int)Math.Floor(Math.Log10(abs)) / 3;
        if (suffixIndex >= suffixes.Length) return number.ToString(format + "E+0");

        double shortNumber = Math.Round(abs / Math.Pow(10, suffixIndex * 3), decimalPlaces);
        // làm tròn lên chạm 1000 (vd 999.996K) thì nhảy sang hậu tố kế (1M)
        if (shortNumber >= 1000 && suffixIndex + 1 < suffixes.Length)
        {
            suffixIndex++;
            shortNumber = Math.Round(abs / Math.Pow(10, suffixIndex * 3), decimalPlaces);
        }

        return (number < 0 ? "-" : "") + shortNumber.ToString(format) + suffixes[suffixIndex];
    }

    // số thường (%, hệ số, chỉ số nhỏ): bỏ phần lẻ nếu chẵn, có lẻ thì làm tròn tối đa 2 chữ số
    public static string ToShortString(this float number) => Math.Round(number, 2).ToString(DecimalFormat);

    // số thường kiểu double: bỏ phần lẻ nếu chẵn, có lẻ thì làm tròn tối đa 2 chữ số
    public static string ToShortString(this double number) => Math.Round(number, 2).ToString(DecimalFormat);
}
