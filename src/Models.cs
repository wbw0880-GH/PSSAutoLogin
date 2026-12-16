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

internal enum LoginStart
{
    Main,
    Settings,
    Dialog,
    Automatic
}

internal sealed class Account
{
    public Account()
    {
        Details = new AccountDetails();
    }

    public string Id { get; set; }
    public string Name { get; set; }
    public string Username { get; set; }
    public string Password { get; set; }
    public AccountDetails Details { get; set; }

    public static bool Duplicate(List<Account> list, Account candidate)
    {
        return list.Exists(delegate(Account item)
        {
            return item.Id != candidate.Id && String.Equals(item.Username.Trim(), candidate.Username.Trim(),
                StringComparison.OrdinalIgnoreCase);
        });
    }

    public bool HasSameContent(Account other)
    {
        return other != null && Id == other.Id && Name == other.Name && Username == other.Username
            && Password == other.Password && Details.Group == other.Details.Group
            && Details.Note == other.Details.Note && Details.Favorite == other.Details.Favorite;
    }

    public override string ToString()
    {
        return Details.Favorite ? "★ " + Name : Name;
    }
}

[DataContract]
internal sealed class AccountDetails
{
    [DataMember(IsRequired = true)] public string Group = String.Empty;
    [DataMember(IsRequired = true)] public string Note = String.Empty;
    [DataMember(IsRequired = true)] public bool Favorite { get; set; }
}

[DataContract]
internal sealed class AccountRecord
{
    [DataMember] public string Id { get; set; }
    [DataMember] public string Name { get; set; }
    [DataMember] public string NameCipher { get; set; }
    [DataMember] public string UsernameCipher { get; set; }
    [DataMember] public string PasswordCipher { get; set; }
    [DataMember] public string DetailsCipher { get; set; }
}

[DataContract]
internal sealed class AccountFile
{
    [DataMember] public int Version { get; set; }
    [DataMember] public List<AccountRecord> Accounts { get; set; }
}

[DataContract]
internal sealed class PointSetting
{
    internal double Scale;
    [DataMember] public bool IsSet { get; set; }
    [DataMember] public double X { get; set; }
    [DataMember] public double Y { get; set; }

    public PointSetting Clone()
    {
        return new PointSetting { IsSet = IsSet, X = X, Y = Y };
    }
}

[DataContract]
internal sealed class ViewSelection
{
    [DataMember] public List<string> Recent;
    [DataMember] public string AccountId;
    [DataMember] public string Group;
    [DataMember] public bool FavoritesOnly;
    [DataMember] public int StartPage;
}

[DataContract]
internal sealed class ConfigData
{
    [DataMember] public bool AutoLaunch { get; set; }
    [DataMember] public bool AutoCheck { get; set; }
    [DataMember] public string SelectionCipher { get; set; }
    [DataMember] public string SwitchShortcut { get; set; }
    [DataMember] public string WindowTitle { get; set; }
    [DataMember] public PointSetting SettingsPoint { get; set; }
    [DataMember] public PointSetting LoginAsPoint { get; set; }
    [DataMember] public PointSetting AccountPoint { get; set; }
    [DataMember] public bool? UseImageRecognition { get; set; }
    [DataMember] public bool UseSlowTyping { get; set; }
    [DataMember] public bool DoubleClickLogin { get; set; }
    [DataMember] public double MatchThreshold { get; set; }
    [DataMember] public int StepTimeoutMs { get; set; }

    public ConfigData Clone()
    {
        return new ConfigData
        {
            WindowTitle = WindowTitle,
            SettingsPoint = SettingsPoint.Clone(),
            LoginAsPoint = LoginAsPoint.Clone(),
            AccountPoint = AccountPoint.Clone(),
            UseImageRecognition = UseImageRecognition,
            UseSlowTyping = UseSlowTyping,
            DoubleClickLogin = DoubleClickLogin,
            MatchThreshold = MatchThreshold,
            StepTimeoutMs = StepTimeoutMs
        };
    }
}

