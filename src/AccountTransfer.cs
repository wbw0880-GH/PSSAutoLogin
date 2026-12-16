using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

// PSSX v1: header | random salt | random IV | AES-CBC ciphertext | HMAC-SHA256.
// The version fixes the work factor and algorithms. Authenticate before decrypting.
internal static class AccountTransfer
{
    private const int Limit = 16 * 1024 * 1024;
    private static readonly byte[] Header = Encoding.ASCII.GetBytes("PSSX0001");

    [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
    private static extern int BCryptOpenAlgorithmProvider(out IntPtr provider, string name, string implementation, uint flags);
    [DllImport("bcrypt.dll")]
    private static extern int BCryptDeriveKeyPBKDF2(IntPtr provider, byte[] secret, int secretLength,
        byte[] salt, int saltLength, ulong iterations, [Out] byte[] output, int length, uint flags);
    [DllImport("bcrypt.dll")]
    private static extern int BCryptCloseAlgorithmProvider(IntPtr provider, uint flags);

    private static void Keys(string phrase, byte[] salt, Aes aes, HMACSHA256 mac)
    {
        if (String.IsNullOrWhiteSpace(phrase) || phrase.Length < 12 || phrase.Length > 256)
            throw new ArgumentException("迁移口令长度应为 12 至 256 个字符。");
        byte[] password = new UTF8Encoding(false, true).GetBytes(phrase);
        byte[] keys = new byte[64], part = new byte[32];
        IntPtr provider = IntPtr.Zero;
        try
        {
            if (BCryptOpenAlgorithmProvider(out provider, "SHA256", null, 8) != 0 ||
                BCryptDeriveKeyPBKDF2(provider, password, password.Length, salt, salt.Length, 600000,
                    keys, keys.Length, 0) != 0) throw new CryptographicException();
            Array.Copy(keys, 0, part, 0, 32);
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = part;
            Array.Copy(keys, 32, part, 0, 32);
            mac.Key = part;
        }
        finally
        {
            if (provider != IntPtr.Zero) BCryptCloseAlgorithmProvider(provider, 0);
            Array.Clear(password, 0, password.Length);
            Array.Clear(keys, 0, keys.Length);
            Array.Clear(part, 0, part.Length);
        }
    }

    public static byte[] Export(List<Account> accounts, string phrase)
    {
        if (accounts.Count == 0 || accounts.Count > 10000) throw new InvalidDataException();
        using (Aes aes = Aes.Create())
        using (HMACSHA256 mac = new HMACSHA256())
        using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
        using (MemoryStream output = new MemoryStream())
        {
            byte[] salt = new byte[16];
            rng.GetBytes(salt);
            aes.GenerateIV();
            Keys(phrase, salt, aes, mac);
            output.Write(Header, 0, Header.Length);
            output.Write(salt, 0, salt.Length);
            output.Write(aes.IV, 0, 16);
            using (ICryptoTransform encrypt = aes.CreateEncryptor())
            using (CryptoStream crypto = new CryptoStream(output, encrypt, CryptoStreamMode.Write, true))
            using (BinaryWriter writer = new BinaryWriter(crypto, new UTF8Encoding(false, true)))
            {
                writer.Write(accounts.Count);
                foreach (Account a in accounts)
                {
                    writer.Write(a.Name); writer.Write(a.Username); writer.Write(a.Password);
                    writer.Write(a.Details.Group); writer.Write(a.Details.Note); writer.Write(a.Details.Favorite);
                }
            }
            if (output.Length + 32 > Limit) throw new InvalidDataException();
            byte[] tag = mac.ComputeHash(output.GetBuffer(), 0, (int)output.Length);
            output.Write(tag, 0, tag.Length);
            return output.ToArray();
        }
    }

    public static List<Account> Import(byte[] data, string phrase)
    {
        if (data.Length < 88 || data.Length > Limit || (data.Length - 72) % 16 != 0) throw new InvalidDataException();
        for (int i = 0; i < Header.Length; i++) if (data[i] != Header[i]) throw new InvalidDataException();
        using (Aes aes = Aes.Create())
        using (HMACSHA256 mac = new HMACSHA256())
        {
            byte[] salt = new byte[16], iv = new byte[16];
            Array.Copy(data, 8, salt, 0, 16);
            Array.Copy(data, 24, iv, 0, 16);
            Keys(phrase, salt, aes, mac);
            byte[] tag = mac.ComputeHash(data, 0, data.Length - 32);
            int difference = 0;
            for (int i = 0; i < tag.Length; i++) difference |= tag[i] ^ data[data.Length - 32 + i];
            if (difference != 0) throw new CryptographicException();
            aes.IV = iv;
            using (ICryptoTransform decrypt = aes.CreateDecryptor())
            using (MemoryStream raw = new MemoryStream(data, 40, data.Length - 72, false))
            using (CryptoStream crypto = new CryptoStream(raw, decrypt, CryptoStreamMode.Read))
            using (BinaryReader reader = new BinaryReader(crypto, new UTF8Encoding(false, true)))
            {
                int count = reader.ReadInt32();
                if (count < 1 || count > 10000) throw new InvalidDataException();
                List<Account> result = new List<Account>();
                for (int i = 0; i < count; i++)
                {
                    Account a = new Account { Id = Guid.NewGuid().ToString("N"), Name = reader.ReadString(),
                        Username = reader.ReadString(), Password = reader.ReadString(),
                        Details = new AccountDetails { Group = reader.ReadString(), Note = reader.ReadString(),
                            Favorite = reader.ReadBoolean() } };
                    if (String.IsNullOrWhiteSpace(a.Username) || String.IsNullOrWhiteSpace(a.Name))
                        throw new InvalidDataException();
                    result.Add(a);
                }
                if (crypto.ReadByte() != -1) throw new InvalidDataException();
                return result;
            }
        }
    }

    internal static List<Account> Merge(List<Account> current, List<Account> incoming)
    {
        List<Account> merged = new List<Account>(current);
        foreach (Account a in incoming) if (!Account.Duplicate(merged, a)) merged.Add(a);
        return merged;
    }
}
