using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

// One UTF-8 resource for UI text. Never concatenate error responses into messages.
static class Words
{
    static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>();
    public static bool Russian { get; private set; }
    public static CultureInfo Culture { get; private set; }

    static Words()
    {
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Strings.txt")))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0) continue;
                var parts = line.Split('|');
                if (parts.Length != 3) throw new InvalidDataException(line);
                Table.Add(parts[0], parts);
            }
        }
        Language(0);
    }

    public static void Language(int language)
    {
        Russian = language == 1 || (language == 0 && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru");
        Culture = CultureInfo.GetCultureInfo(Russian ? "ru-RU" : "en-US");
    }

    public static string Get(string key, params object[] args)
    {
        string value = Table[key][Russian ? 1 : 2];
        return args.Length == 0 ? value : string.Format(Culture, value, args);
    }

    public static string Size(double amount)
    {
        int unit = 0;
        while (amount >= 1024 && unit < 4) {unit++; amount /= 1024;}
        return amount.ToString(amount < 10 && unit > 0 ? "0.##" : "0.#", Culture) + " " +
            Get(new[]{"byte","kib","mib","gib","tib"}[unit]);
    }

    public static string Time(TimeSpan duration)
    {
        return ((int)duration.TotalHours).ToString("00") + duration.ToString(@"\:mm\:ss");
    }
}
