namespace AlacakTakip.API.Authentication;

/// <summary>[Authorize(Roles = ...)] için sabitler. Değerler UserRole enum adlarıyla aynıdır.</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Maker = "Maker";
    public const string Checker = "Checker";

    /// <summary>Kayıt oluşturabilenler.</summary>
    public const string CanWrite = Admin + "," + Maker;

    /// <summary>Onay bekleyen tahsilatı onaylayabilen/reddedebilenler.</summary>
    public const string CanApprove = Admin + "," + Checker;
}