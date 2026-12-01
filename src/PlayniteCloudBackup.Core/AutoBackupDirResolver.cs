using System;
using System.Text;
using System.Text.RegularExpressions;

namespace PlayniteCloudBackup.Core
{
    /// Resolves AutoBackupDir from the Playnite main config, falling back to the default dir when missing or unparsable.
    public static class AutoBackupDirResolver
    {
        private static readonly Regex DirField = new Regex("\"AutoBackupDir\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Compiled);

        public static string Resolve(string configJson, string fallbackDir)
        {
            if (string.IsNullOrEmpty(configJson))
            {
                return fallbackDir;
            }

            var m = DirField.Match(configJson);
            if (!m.Success)
            {
                return fallbackDir;
            }

            var value = Unescape(m.Groups[1].Value);
            return string.IsNullOrEmpty(value) ? fallbackDir : value;
        }

        private static string Unescape(string value)
        {
            var sb = new StringBuilder(value.Length);
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] != '\\' || i + 1 >= value.Length)
                {
                    sb.Append(value[i]);
                    continue;
                }

                i++;
                if (value[i] == 'u' && i + 4 < value.Length
                    && uint.TryParse(value.Substring(i + 1, 4), System.Globalization.NumberStyles.HexNumber, null, out var code))
                {
                    sb.Append((char)code);
                    i += 4;
                    continue;
                }

                sb.Append(value[i] switch
                {
                    '"' => '"',
                    '\\' => '\\',
                    '/' => '/',
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    'b' => '\b',
                    'f' => '\f',
                    _ => value[i]
                });
            }

            return sb.ToString();
        }
    }
}
