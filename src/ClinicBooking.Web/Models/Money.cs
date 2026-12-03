using System.Globalization;

namespace ClinicBooking.Web.Models;

/// <summary>All fees in the app are in Indian rupees.</summary>
public static class Money
{
    public const string Symbol = "₹";

    private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");

    /// <summary>For example ₹1,500 or ₹1,25,000 (Indian digit grouping). Paise are shown only when present.</summary>
    public static string Inr(decimal amount) =>
        amount.ToString(amount % 1 == 0 ? "C0" : "C2", India);
}
