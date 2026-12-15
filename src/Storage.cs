using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static class Storage
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("PSSAutoLogin.CurrentUser.v1");
    private static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PSSAutoLogin");
    private static readonly string AccountPath = Path.Combine(DataDirectory, "accounts.dat");
    private static readonly string ConfigPath = Path.Combine(DataDirectory, "settings.json");
    private static bool accountsLoaded;

    public static List<Account> LoadAccounts()
    {
        accountsLoaded = false;
        List<Account> result;
        try
        {
            result = DecodeAccounts(Deserialize<AccountFile>(AccountPath));
        }
        catch (FileNotFoundException)
        {
            result = new List<Account>();
        }
        catch (DirectoryNotFoundException)
        {
            result = new List<Account>();
        }
        accountsLoaded = true;
        return result;
    }

    private static List<Account> DecodeAccounts(AccountFile file)
    {
        if (file == null || file.Accounts == null) throw new InvalidDataException();
        List<Account> result = new List<Account>();
        HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AccountRecord record in file.Accounts)
        {
            if (record == null || String.IsNullOrWhiteSpace(record.Id) || !ids.Add(record.Id)
                || String.IsNullOrWhiteSpace(record.Name)) throw new InvalidDataException();
            string username = Unprotect(record.UsernameCipher);
            if (String.IsNullOrWhiteSpace(username)) throw new InvalidDataException();
            result.Add(new Account
            {
                Id = record.Id,
                Name = record.Name,
                Username = username,
                Password = Unprotect(record.PasswordCipher)
            });
        }
        return result;
    }

    public static void SaveAccounts(List<Account> accounts)
    {
        if (!accountsLoaded) throw new InvalidOperationException("账号文件未成功读取，已禁止写入。");
        Directory.CreateDirectory(DataDirectory);
        AccountFile file = new AccountFile { Accounts = new List<AccountRecord>() };
        foreach (Account account in accounts)
        {
            file.Accounts.Add(new AccountRecord
            {
                Id = account.Id,
                Name = account.Name,
                UsernameCipher = Protect(account.Username),
                PasswordCipher = Protect(account.Password)
            });
        }
        Serialize(AccountPath, file);
    }

    public static ConfigData LoadConfig()
    {
        if (File.Exists(ConfigPath))
        {
            try
            {
                ConfigData loaded = Deserialize<ConfigData>(ConfigPath);
                if (loaded != null) return NormalizeConfig(loaded);
            }
            catch
            {
            }
        }
        return NormalizeConfig(new ConfigData());
    }

    public static void SaveConfig(ConfigData config)
    {
        Directory.CreateDirectory(DataDirectory);
        Serialize(ConfigPath, config);
    }

    private static ConfigData NormalizeConfig(ConfigData config)
    {
        if (String.IsNullOrWhiteSpace(config.WindowTitle)) config.WindowTitle = "Pixel Starships";
        if (config.SettingsPoint == null) config.SettingsPoint = new PointSetting();
        if (config.LoginAsPoint == null) config.LoginAsPoint = new PointSetting();
        if (config.AccountPoint == null) config.AccountPoint = new PointSetting();
        if (!config.UseImageRecognition.HasValue) config.UseImageRecognition = true;
        if (config.MatchThreshold < 0.5 || config.MatchThreshold > 0.99) config.MatchThreshold = 0.88;
        if (config.StepTimeoutMs < 1000 || config.StepTimeoutMs > 30000) config.StepTimeoutMs = 5000;
        return config;
    }

    private static string Protect(string value)
    {
        byte[] clear = Encoding.UTF8.GetBytes(value ?? String.Empty);
        byte[] encrypted = ProtectedData.Protect(clear, Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encrypted);
    }

    private static string Unprotect(string value)
    {
        byte[] encrypted = Convert.FromBase64String(value);
        byte[] clear = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(clear);
    }

    private static void Serialize<T>(string path, T value)
    {
        string temporaryPath = path + ".tmp";
        DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
        using (FileStream stream = File.Create(temporaryPath))
        {
            serializer.WriteObject(stream, value);
        }
        File.Copy(temporaryPath, path, true);
        File.Delete(temporaryPath);
    }

    private static T Deserialize<T>(string path)
    {
        DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
        using (FileStream stream = File.OpenRead(path))
        {
            return (T)serializer.ReadObject(stream);
        }
    }
}

