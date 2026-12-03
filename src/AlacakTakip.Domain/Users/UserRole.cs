namespace AlacakTakip.Domain.Users;

public enum UserRole
{
    Admin,   // her şeyi yapabilir
    Maker,   // kayıt oluşturur (cari, fatura, tahsilat)
    Checker  // eşik üstü tahsilatları onaylar (Faz 3.2), kayıt oluşturamaz
}