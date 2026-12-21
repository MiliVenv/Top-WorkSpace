using System.Security.Cryptography;

namespace TopWorkspace.Data
{
    // Хеширование паролей по алгоритму PBKDF2 (SHA-512) со случайной солью
    public static class PasswordHasher
    {
        private const int SaltSize = 16;
        private const int HashSize = 64;
        private const int Iterations = 100_000;

        public static (byte[] Hash, byte[] Salt) Hash(string password)
        {
            // Генерируем новую соль и считаем хеш пароля
            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA512, HashSize);
            return (hash, salt);
        }

        public static bool Verify(string password, byte[] hash, byte[] salt)
        {
            // Сравниваем за постоянное время, чтобы не раскрывать информацию по задержке
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA512, HashSize);
            return CryptographicOperations.FixedTimeEquals(actual, hash);
        }
    }
}
