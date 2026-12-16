using System;
using System.Security.Cryptography;
using System.Text;

namespace ServiceDesk.Infrastructure
{
    /// <summary>Хеширование паролей (SHA-256, нижний регистр, 64 символа).</summary>
    public static class Crypto
    {
        public static string Sha256Hex(string input)
        {
            if (input == null) input = string.Empty;
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>Сравнение хеша из БД с введённым паролем (без учёта регистра хеша).</summary>
        public static bool Verify(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(storedHash)) return false;
            string calc = Sha256Hex(password);
            return string.Equals(calc, storedHash.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Похоже ли значение на корректный SHA-256 хеш.</summary>
        public static bool LooksLikeHash(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            string v = value.Trim();
            if (v.Length != 64) return false;
            foreach (char c in v)
            {
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!ok) return false;
            }
            return true;
        }
    }
}
