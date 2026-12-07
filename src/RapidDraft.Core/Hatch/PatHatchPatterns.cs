using System.Globalization;
using System.Text;

namespace RapidDraft.Core.Hatch;

/// <summary>PAT 图案解析与内置图案。</summary>
public static class PatHatchPatterns
{
    public const int MaxFileBytes = 2 * 1024 * 1024;
    public const int MaxPatterns = 256;
    public const int MaxLineFamilies = 4096;
    public const int MaxDashes = 64;

    public static PatPattern Solid() => new PatPattern { Name = "Solid" };

    public static PatPattern Horizontal(float spacing) =>
        new PatPattern { Name = "Horizontal", Lines = { new PatLineFamily { Angle = 0, DeltaY = spacing } } };

    public static PatPattern Vertical(float spacing) =>
        new PatPattern { Name = "Vertical", Lines = { new PatLineFamily { Angle = 90, DeltaY = spacing } } };

    public static PatPattern Cross(float spacing) =>
        new PatPattern
        {
            Name = "Cross",
            Lines =
            {
                new PatLineFamily { Angle = 0, DeltaY = spacing },
                new PatLineFamily { Angle = 90, DeltaY = spacing }
            }
        };

    /// <summary>读取 PAT 文件并做编码识别：UTF-16 BOM → UTF-8（严格）→ GBK(936)。</summary>
    public static string ReadFile(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length > MaxFileBytes)
        {
            throw new InvalidDataException("PAT 文件过大。");
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        }

        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(936).GetString(bytes);
        }
    }

    /// <summary>解析 PAT 文本为图案列表。容错 0x1A、注释、GBK/UTF-8/UTF-16。</summary>
    public static IReadOnlyList<PatPattern> Parse(string text)
    {
        text = text.Replace("\u001a", "").TrimStart('\ufeff'); // 剥 0x1A 与 UTF-8 BOM
        var patterns = new List<PatPattern>();
        PatPattern? current = null;
        int totalLines = 0;

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            int semi = line.IndexOf(';'); // 剥行内注释
            if (semi >= 0)
            {
                line = line.Substring(0, semi);
            }
            line = line.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith('*'))
            {
                string header = line.Substring(1);
                int comma = header.IndexOf(',');
                string name = (comma >= 0 ? header.Substring(0, comma) : header).Trim();
                string desc = comma >= 0 ? header.Substring(comma + 1).Trim() : "";
                if (patterns.Count >= MaxPatterns)
                {
                    throw new InvalidDataException("PAT 图案过多。");
                }
                current = new PatPattern { Name = name, Description = desc };
                patterns.Add(current);
                continue;
            }

            if (current == null)
            {
                continue;
            }

            var nums = new List<float>();
            bool valid = true;
            foreach (string part in line.Split(','))
            {
                if (!float.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || !float.IsFinite(v))
                {
                    valid = false;
                    break;
                }
                nums.Add(v);
            }
            if (!valid || nums.Count < 5)
            {
                continue;
            }

            var fam = new PatLineFamily { Angle = nums[0], X = nums[1], Y = nums[2], DeltaX = nums[3], DeltaY = nums[4] };
            if (Math.Abs(fam.DeltaY) <= 1e-9f)
            {
                continue;
            }
            if (nums.Count - 5 > MaxDashes)
            {
                throw new InvalidDataException("线族虚线过多。");
            }
            for (int i = 5; i < nums.Count; i++)
            {
                fam.Dashes.Add(nums[i]);
            }
            if (fam.Dashes.Count > 0 && fam.Dashes.Sum(Math.Abs) <= 1e-9f)
            {
                continue;
            }

            current.Lines.Add(fam);
            totalLines++;
            if (totalLines > MaxLineFamilies)
            {
                throw new InvalidDataException("线族过多。");
            }
        }

        return patterns;
    }

    /// <summary>推荐填充比例 = 20 / 中位数间距（间距取 min(|deltaY|, Σ|dash|)）。</summary>
    public static float RecommendedScale(PatPattern pattern)
    {
        if (pattern.Lines.Count == 0)
        {
            return 20f;
        }
        var spacings = pattern.Lines
            .Select(l => Math.Min(Math.Abs(l.DeltaY), l.Dashes.Count > 0 ? l.Dashes.Sum(Math.Abs) : Math.Abs(l.DeltaY)))
            .OrderBy(x => x)
            .ToList();
        float median = spacings[spacings.Count / 2];
        return median > 1e-6f ? 20f / median : 20f;
    }
}
