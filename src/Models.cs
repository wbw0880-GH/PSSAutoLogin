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
    public string Id { get; set; }
    public string Name { get; set; }
    public string Username { get; set; }
    public string Password { get; set; }

    public override string ToString()
    {
        return Name;
    }
}

[DataContract]
internal sealed class AccountRecord
{
    [DataMember] public string Id { get; set; }
    [DataMember] public string Name { get; set; }
    [DataMember] public string NameCipher { get; set; }
    [DataMember] public string UsernameCipher { get; set; }
    [DataMember] public string PasswordCipher { get; set; }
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
    [DataMember] public bool IsSet { get; set; }
    [DataMember] public double X { get; set; }
    [DataMember] public double Y { get; set; }

    public PointSetting Clone()
    {
        return new PointSetting { IsSet = IsSet, X = X, Y = Y };
    }
}

[DataContract]
internal sealed class ConfigData
{
    [DataMember] public string WindowTitle { get; set; }
    [DataMember] public PointSetting SettingsPoint { get; set; }
    [DataMember] public PointSetting LoginAsPoint { get; set; }
    [DataMember] public PointSetting AccountPoint { get; set; }
    [DataMember] public bool? UseImageRecognition { get; set; }
    [DataMember] public bool UseSlowTyping { get; set; }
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
            MatchThreshold = MatchThreshold,
            StepTimeoutMs = StepTimeoutMs
        };
    }
}

