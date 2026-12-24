using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace G6Tool
{
    public enum FixMode
    {
        None,
        EnToTh,
        EnCapsToTh,
        ThToEn,
        ThCapsToTh,
        EnCapsFix,
        ThaiTypo,
        Mixed
    }

    public enum TargetLayout
    {
        None,
        Thai,
        English
    }

    public struct FixResult
    {
        public bool Changed;
        public string FixedText;
        public FixMode Mode;
        public TargetLayout TargetLayout;
    }

    // Converts accidentally mistyped Thai/English text (Kedmanee <-> US QWERTY), CapsLock mistakes,
    // mixed-script segments, and common lightweight Thai typos — silently with no popup toast.
    internal static class LayoutFixer
    {
        // Paired physical keys on US QWERTY <-> Thai Kedmanee (unshifted, then shifted)
        const string EnUnshifted = "`1234567890-=qwertyuiop[]\\asdfghjkl;'zxcvbnm,./";
        const string ThUnshifted = "_ๅ/-ภถุึคตจขชๆไำพะัีรนยบลฃฟหกดเ้่าสวงผปแอิืทมใฝ";
        const string EnShifted   = "~!@#$%^&*()_+QWERTYUIOP{}|ASDFGHJKL:\"ZXCVBNM<>?";
        const string ThShifted   = "%+๑๒๓๔ู฿๕๖๗๘๙๐\"ฎฑธํ๊ณฯญฐ,ฅฤฆฏโฌ็๋ษศซ.()ฉฮฺ์?ฒฬฦ";

        static readonly Dictionary<char, char> EnToThMap = new Dictionary<char, char>();
        static readonly Dictionary<char, char> ThToEnMap = new Dictionary<char, char>();
        static readonly Dictionary<char, char> ThInvertShiftMap = new Dictionary<char, char>();

        static readonly HashSet<char> ThLeadingVowels = new HashSet<char>("เแโไใ");
        static readonly HashSet<char> ThAboveBelowVowels = new HashSet<char>("ิีึืุูั็ํฺ");
        static readonly HashSet<char> ThToneMarks = new HashSet<char>("่้๊๋์");
        static readonly HashSet<char> ThCommonConsonants = new HashSet<char>("กขคงจชดตทนบปผฝพฟมยรลวสหอ");
        static readonly HashSet<char> ThRareConsonants = new HashSet<char>("ฃฅฆฌฎฏฐฑฒณษศ");
        static readonly HashSet<char> ThNoRepeatVowels = new HashSet<char>("ิีึืุูั็ำะไใโแ่้๊๋์");
        static readonly HashSet<char> ThSwapableVowels = new HashSet<char>("ิีึืุูั");

        // Curated 100%-unambiguous Thai typos (never match valid Thai words)
        static readonly KeyValuePair<string, string>[] SafeThaiTypos =
        {
            // h (้) instead of Shift+h (็)
            P("แข้งแรง", "แข็งแรง"),
            P("สวัสดีคัรบ", "สวัสดีครับ"),
            P("อินเตอเนต", "อินเทอร์เน็ต"),
            P("พาสเวิด", "พาสเวิร์ด"),
            P("เป้น", "เป็น"),
            P("เห้น", "เห็น"),
            P("เต้ม", "เต็ม"),
            P("เล้ก", "เล็ก"),
            P("เจ้บ", "เจ็บ"),
            P("เก้บ", "เก็บ"),
            P("เด้ก", "เด็ก"),
            P("เช้ด", "เช็ด"),
            P("เช้ค", "เช็ค"),
            P("เด้ด", "เด็ด"),
            P("เป้ด", "เป็ด"),
            P("เห้ด", "เห็ด"),
            P("เบ้ด", "เบ็ด"),
            P("เม้ด", "เม็ด"),
            P("เย้บ", "เย็บ"),
            P("เล้บ", "เล็บ"),
            P("เข้ด", "เข็ด"),
            P("เค้ม", "เค็ม"),
            P("เสร้จ", "เสร็จ"),
            P("เส้จ", "เสร็จ"),
            P("เท้จ", "เท็จ"),
            P("เพ้ชร", "เพชร"),
            P("เซ้ต", "เซ็ต"),
            P("เว้บ", "เว็บ"),
            P("เหม้น", "เหม็น"),
            // Shift+h (็) instead of h (้)
            P("เข็า", "เข้า"),
            P("เก็า", "เก้า"),
            P("เช็า", "เช้า"),
            P("เจ็า", "เจ้า"),
            P("เท็า", "เท้า"),
            P("เน็า", "เน่า"),
            P("เป็า", "เป้า"),
            P("เฝ็า", "เฝ้า"),
            // Common transpositions / misspellings
            P("ต้งอ", "ต้อง"),
            P("ตอ้ง", "ต้อง"),
            P("ดัวย", "ด้วย"),
            P("คัรบ", "ครับ"),
            P("ทงั้", "ทั้ง"),
            P("มัย้", "มั้ย"),
            P("ไมไ่ด้", "ไม่ได้"),
            P("เหมิอน", "เหมือน"),
            P("เหมืนอ", "เหมือน"),
            P("ข้อมลู", "ข้อมูล"),
            P("ขอบคณุ", "ขอบคุณ"),
            P("ขอบคุน", "ขอบคุณ"),
            P("ประมาน", "ประมาณ"),
            P("อนุญาติ", "อนุญาต"),
            P("สังเกตุ", "สังเกต"),
            P("โอกาศ", "โอกาส"),
            P("โปรแกม", "โปรแกรม")
        };

        static KeyValuePair<string, string> P(string k, string v) { return new KeyValuePair<string, string>(k, v); }

        static LayoutFixer()
        {
            for (int i = 0; i < EnUnshifted.Length; i++)
            {
                char eu = EnUnshifted[i];
                char tu = ThUnshifted[i];
                char es = EnShifted[i];
                char ts = ThShifted[i];

                if (!EnToThMap.ContainsKey(eu)) EnToThMap[eu] = tu;
                if (!EnToThMap.ContainsKey(es)) EnToThMap[es] = ts;
                if (!ThToEnMap.ContainsKey(tu)) ThToEnMap[tu] = eu;
                if (!ThToEnMap.ContainsKey(ts)) ThToEnMap[ts] = es;

                if (!ThInvertShiftMap.ContainsKey(tu)) ThInvertShiftMap[tu] = ts;
                if (!ThInvertShiftMap.ContainsKey(ts)) ThInvertShiftMap[ts] = tu;
            }
        }

        public static string MapEnToTh(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                char mapped;
                sb.Append(EnToThMap.TryGetValue(c, out mapped) ? mapped : c);
            }
            return sb.ToString();
        }

        public static string MapThToEn(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                char mapped;
                sb.Append(ThToEnMap.TryGetValue(c, out mapped) ? mapped : c);
            }
            return sb.ToString();
        }

        public static string InvertAsciiLetters(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c >= 'a' && c <= 'z') sb.Append((char)(c - 32));
                else if (c >= 'A' && c <= 'Z') sb.Append((char)(c + 32));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static string InvertThaiShift(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                char mapped;
                sb.Append(ThInvertShiftMap.TryGetValue(c, out mapped) ? mapped : c);
            }
            return sb.ToString();
        }

        // Lightweight 3-layer Thai typo fixer (structural rules + abnormal stutter + safe dictionary)
        public static string FixThaiTypos(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            // Layer 1: structural vowel/tone mark normalization
            string s = text.Replace("เเ", "แ").Replace("\u0E4D\u0E32", "ำ");

            // Swap inverted ToneMark + Above/Below Vowel (e.g., ท่ี -> ที่, ก้ั -> กั้)
            var chars = s.ToCharArray();
            for (int i = 0; i < chars.Length - 1; i++)
            {
                if (ThToneMarks.Contains(chars[i]) && ThSwapableVowels.Contains(chars[i + 1]))
                {
                    char tmp = chars[i];
                    chars[i] = chars[i + 1];
                    chars[i + 1] = tmp;
                }
            }
            s = new string(chars);

            // Deduplicate repeated Thai vowels/tone marks that can never repeat
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (i > 0 && c == s[i - 1] && ThNoRepeatVowels.Contains(c))
                    continue;
                sb.Append(c);
            }
            s = sb.ToString();

            // Layer 2: abnormal Thai consonant stutter
            // 2a) Consecutive doubled consonant pairs (AABB, e.g. ททดดสอบ -> ทดสอบ, ปปรระะชุม -> ประชุม)
            sb.Length = 0;
            int idx = 0;
            while (idx < s.Length)
            {
                if (idx + 3 < s.Length &&
                    IsThaiConsonant(s[idx]) && s[idx] == s[idx + 1] && s[idx] != 'อ' &&
                    IsThaiConsonant(s[idx + 2]) && s[idx + 2] == s[idx + 3] &&
                    s[idx] != s[idx + 2])
                {
                    // Collapse a run of 2+ consecutive doubled Thai letters (consonants or vowels)
                    while (idx + 1 < s.Length && IsThaiChar(s[idx]) && s[idx] == s[idx + 1])
                    {
                        sb.Append(s[idx]);
                        idx += 2;
                    }
                    continue;
                }
                sb.Append(s[idx]);
                idx++;
            }
            s = sb.ToString();

            // 2b) 3+ identical Thai consonants NOT at the end of a word (preserves chat elongation like มากกก)
            sb.Length = 0;
            idx = 0;
            while (idx < s.Length)
            {
                if (IsThaiConsonant(s[idx]))
                {
                    int end = idx + 1;
                    while (end < s.Length && s[end] == s[idx]) end++;
                    int runLen = end - idx;
                    bool followedByThai = (end < s.Length && IsThaiChar(s[end]));
                    if (runLen >= 3 && followedByThai)
                    {
                        sb.Append(s[idx]);
                        idx = end;
                        continue;
                    }
                }
                sb.Append(s[idx]);
                idx++;
            }
            s = sb.ToString();

            // Layer 3: curated 100%-unambiguous Thai typo dictionary
            for (int i = 0; i < SafeThaiTypos.Length; i++)
            {
                if (s.IndexOf(SafeThaiTypos[i].Key, StringComparison.Ordinal) >= 0)
                    s = s.Replace(SafeThaiTypos[i].Key, SafeThaiTypos[i].Value);
            }

            // Context-safe fixes: "ก้" -> "ก็" when NOT part of ก้ม/ก้น/ก้ง/ก้อ/etc., and "โทรศัพท" without ์
            s = FixContextSensitiveThaiTypos(s);
            return s;
        }

        static string FixContextSensitiveThaiTypos(string s)
        {
            if (s.IndexOf("ก้", StringComparison.Ordinal) < 0 && s.IndexOf("โทรศัพท", StringComparison.Ordinal) < 0)
                return s;

            var sb = new StringBuilder(s.Length + 4);
            int i = 0;
            while (i < s.Length)
            {
                if (i + 1 < s.Length && s[i] == 'ก' && s[i + 1] == '้')
                {
                    char prev = i > 0 ? s[i - 1] : '\0';
                    char next = i + 2 < s.Length ? s[i + 2] : '\0';
                    // Never touch แก้/เก้/โก้/ไก้ (preceded by leading vowel) or ก้ม/ก้น/ก้ง/ก้อ/ก้า/etc.
                    bool precededByLeadingVowel = ThLeadingVowels.Contains(prev);
                    bool looksLikeValidWord = next == 'ม' || next == 'น' || next == 'ง' || next == 'อ' ||
                                              next == 'า' || next == 'ย' || next == 'ว' || next == 'บ' ||
                                              next == 'ด' || next == 'ก' || next == 'ป' || next == 'ต';
                    if (!precededByLeadingVowel && !looksLikeValidWord)
                    {
                        sb.Append("ก็");
                        i += 2;
                        continue;
                    }
                }
                if (i + 7 <= s.Length && string.CompareOrdinal(s, i, "โทรศัพท", 0, 7) == 0)
                {
                    char next = i + 7 < s.Length ? s[i + 7] : '\0';
                    if (next != '์')
                    {
                        sb.Append("โทรศัพท์");
                        i += 7;
                        continue;
                    }
                }
                sb.Append(s[i]);
                i++;
            }
            return sb.ToString();
        }

        // Smart Segment / Tail Fixer: handles both full-box wrong layout and mixed text
        // (e.g. "สวัสดีครับ วันนี้คุยเรื่อง dkimf]v'" -> "สวัสดีครับ วันนี้คุยเรื่อง การทดลอง")
        // plus lightweight Thai typo fixing on Thai segments.
        public static FixResult Fix(string text)
        {
            var none = new FixResult { Changed = false, FixedText = text, Mode = FixMode.None, TargetLayout = TargetLayout.None };
            if (string.IsNullOrWhiteSpace(text)) return none;

            int thaiCount = 0, asciiLetterCount = 0;
            foreach (char c in text)
            {
                if (IsThaiChar(c)) thaiCount++;
                else if (IsAsciiLetter(c)) asciiLetterCount++;
            }

            // Pure single-script input: run direct whole-text fix + Thai typo fix
            if (thaiCount == 0 || asciiLetterCount == 0)
            {
                var r = FixSingleBlock(text);
                string fixedText = r.Changed ? r.FixedText : text;
                FixMode mode = r.Mode;
                TargetLayout layout = r.TargetLayout;

                if (ContainsThai(fixedText))
                {
                    string typoFixed = FixThaiTypos(fixedText);
                    if (typoFixed != fixedText)
                    {
                        fixedText = typoFixed;
                        if (mode == FixMode.None) mode = FixMode.ThaiTypo;
                        if (layout == TargetLayout.None) layout = TargetLayout.Thai;
                    }
                }

                if (fixedText == text) return none;
                return new FixResult { Changed = true, FixedText = fixedText, Mode = mode, TargetLayout = layout };
            }

            // Mixed Thai + ASCII input: split into script runs (preserving whitespace and newlines)
            // so valid Thai prefix stays untouched while wrong-layout tail/segment is fixed.
            var sb = new StringBuilder(text.Length);
            bool anyLayoutFixed = false;
            bool anyTypoFixed = false;
            FixMode lastMode = FixMode.None;
            TargetLayout lastLayout = TargetLayout.None;

            var segments = SplitByScript(text);
            for (int i = 0; i < segments.Count; i++)
            {
                string seg = segments[i];
                if (string.IsNullOrWhiteSpace(seg))
                {
                    sb.Append(seg);
                    continue;
                }

                var r = FixSingleBlock(seg);
                string outSeg = r.Changed ? r.FixedText : seg;
                if (r.Changed)
                {
                    anyLayoutFixed = true;
                    lastMode = r.Mode;
                    lastLayout = r.TargetLayout;
                }

                if (ContainsThai(outSeg))
                {
                    string typoFixed = FixThaiTypos(outSeg);
                    if (typoFixed != outSeg)
                    {
                        outSeg = typoFixed;
                        anyTypoFixed = true;
                        if (lastLayout == TargetLayout.None) lastLayout = TargetLayout.Thai;
                    }
                }

                sb.Append(outSeg);
            }

            string resultText = sb.ToString();
            if (resultText == text) return none;

            FixMode finalMode = anyLayoutFixed ? (anyTypoFixed ? FixMode.Mixed : lastMode) : FixMode.ThaiTypo;
            return new FixResult { Changed = true, FixedText = resultText, Mode = finalMode, TargetLayout = lastLayout };
        }

        // Splits text into alternating runs of: newlines, Thai-script runs, and ASCII-script runs.
        // Whitespace between tokens of the same script stays inside the same run so multi-word
        // wrong-layout phrases (e.g. "l;ylfu8iy[ dkimf]v'") are scored together.
        static List<string> SplitByScript(string text)
        {
            var result = new List<string>();
            int i = 0;
            while (i < text.Length)
            {
                // Preserve line breaks as boundaries
                if (text[i] == '\r' || text[i] == '\n')
                {
                    int start = i;
                    while (i < text.Length && (text[i] == '\r' || text[i] == '\n')) i++;
                    result.Add(text.Substring(start, i - start));
                    continue;
                }

                // Preserve horizontal whitespace between different script runs
                if (text[i] == ' ' || text[i] == '\t')
                {
                    int start = i;
                    while (i < text.Length && (text[i] == ' ' || text[i] == '\t')) i++;
                    result.Add(text.Substring(start, i - start));
                    continue;
                }

                // Classify current non-whitespace token (Thai vs ASCII)
                bool isThaiRun = IsThaiChar(text[i]);
                int segStart = i;
                while (i < text.Length && text[i] != '\r' && text[i] != '\n')
                {
                    if (text[i] == ' ' || text[i] == '\t')
                    {
                        // Look ahead past spaces: if the next token is the same script, merge into this run
                        int ws = i;
                        while (ws < text.Length && (text[ws] == ' ' || text[ws] == '\t')) ws++;
                        if (ws < text.Length && text[ws] != '\r' && text[ws] != '\n' && IsThaiChar(text[ws]) == isThaiRun)
                        {
                            i = ws;
                            continue;
                        }
                        break;
                    }
                    if (IsThaiChar(text[i]) != isThaiRun) break;
                    i++;
                }
                result.Add(text.Substring(segStart, i - segStart));
            }
            return result;
        }

        static FixResult FixSingleBlock(string text)
        {
            var none = new FixResult { Changed = false, FixedText = text, Mode = FixMode.None, TargetLayout = TargetLayout.None };
            if (string.IsNullOrWhiteSpace(text)) return none;

            int thaiCount = 0, asciiLetterCount = 0, upperCount = 0, lowerCount = 0;
            foreach (char c in text)
            {
                if (IsThaiChar(c)) thaiCount++;
                else if (c >= 'A' && c <= 'Z') { asciiLetterCount++; upperCount++; }
                else if (c >= 'a' && c <= 'z') { asciiLetterCount++; lowerCount++; }
            }

            double origScore = Math.Max(ScoreThai(text), ScoreEnglish(text));

            string bestText = text;
            FixMode bestMode = FixMode.None;
            TargetLayout bestLayout = TargetLayout.None;
            double bestScore = origScore;

            // Candidate 1: EN -> TH (forgot to switch to Thai)
            if (asciiLetterCount > 0 || thaiCount == 0)
            {
                string c1 = MapEnToTh(text);
                if (c1 != text)
                {
                    double s1 = ScoreThai(c1);
                    if (s1 > bestScore + 1.5)
                    {
                        bestScore = s1; bestText = c1; bestMode = FixMode.EnToTh; bestLayout = TargetLayout.Thai;
                    }
                }

                // Candidate 2: EN + CapsLock -> TH
                if (upperCount > 0)
                {
                    string c2 = MapEnToTh(InvertAsciiLetters(text));
                    if (c2 != text)
                    {
                        double s2 = ScoreThai(c2);
                        if (s2 > bestScore + 1.5)
                        {
                            bestScore = s2; bestText = c2; bestMode = FixMode.EnCapsToTh; bestLayout = TargetLayout.Thai;
                        }
                    }
                }
            }

            // Candidate 3 & 4: Thai-dominant input -> TH->EN or TH+CapsLock->TH
            if (thaiCount > 0)
            {
                string c3 = MapThToEn(text);
                if (c3 != text)
                {
                    double s3 = ScoreEnglish(c3);
                    if (s3 > bestScore + 1.5)
                    {
                        bestScore = s3; bestText = c3; bestMode = FixMode.ThToEn; bestLayout = TargetLayout.English;
                    }
                }

                string c4 = InvertThaiShift(text);
                if (c4 != text)
                {
                    double s4 = ScoreThai(c4);
                    if (s4 > bestScore + 1.5)
                    {
                        bestScore = s4; bestText = c4; bestMode = FixMode.ThCapsToTh; bestLayout = TargetLayout.Thai;
                    }
                }
            }

            // Candidate 5: EN + CapsLock -> EN (e.g. "hELLO wORLD" or "THIS IS A TEST")
            if (thaiCount == 0 && asciiLetterCount >= 3 && upperCount > lowerCount)
            {
                string c5 = InvertAsciiLetters(text);
                double s5 = ScoreEnglish(c5);
                if (s5 > bestScore + 1.0)
                {
                    bestScore = s5; bestText = c5; bestMode = FixMode.EnCapsFix; bestLayout = TargetLayout.English;
                }
            }

            if (bestMode == FixMode.None || bestText == text) return none;
            return new FixResult { Changed = true, FixedText = bestText, Mode = bestMode, TargetLayout = bestLayout };
        }

        static bool ContainsThai(string s)
        {
            foreach (char c in s) if (IsThaiChar(c)) return true;
            return false;
        }

        static bool IsThaiChar(char c) { return c >= '\u0E00' && c <= '\u0E7F'; }
        static bool IsThaiConsonant(char c) { return c >= '\u0E01' && c <= '\u0E2E'; }
        static bool IsAsciiLetter(char c) { return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'); }
        static bool IsEnglishVowel(char c)
        {
            char l = (c >= 'A' && c <= 'Z') ? (char)(c + 32) : c;
            return l == 'a' || l == 'e' || l == 'i' || l == 'o' || l == 'u' || l == 'y';
        }

        static double ScoreThai(string s)
        {
            double score = 0;
            int thaiChars = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                char prev = i > 0 ? s[i - 1] : '\0';
                char next = i + 1 < s.Length ? s[i + 1] : '\0';

                if (char.IsWhiteSpace(c)) continue;

                if (IsThaiConsonant(c))
                {
                    thaiChars++;
                    if (ThCommonConsonants.Contains(c)) score += 2.6;
                    else if (ThRareConsonants.Contains(c)) score += 0.5;
                    else score += 1.5;
                }
                else if (ThLeadingVowels.Contains(c))
                {
                    thaiChars++;
                    score += IsThaiConsonant(next) ? 2.5 : -3.5;
                }
                else if (c == 'า' || c == 'ะ' || c == 'ำ')
                {
                    thaiChars++;
                    bool validPrev = IsThaiConsonant(prev) || ThToneMarks.Contains(prev) || ThAboveBelowVowels.Contains(prev) || prev == 'า';
                    score += validPrev ? 2.2 : -3.5;
                }
                else if (c == 'ๅ')
                {
                    thaiChars++;
                    score += (prev == 'ฤ' || prev == 'ฦ') ? 2.0 : -3.0;
                }
                else if (ThAboveBelowVowels.Contains(c))
                {
                    thaiChars++;
                    if (c == 'ฺ' || c == 'ํ')
                        score += IsThaiConsonant(prev) ? 0.1 : -4.0;
                    else
                        score += IsThaiConsonant(prev) ? 2.6 : -4.5;
                }
                else if (ThToneMarks.Contains(c))
                {
                    thaiChars++;
                    bool validPrev = IsThaiConsonant(prev) || (ThAboveBelowVowels.Contains(prev) && prev != '็');
                    if (!validPrev) score -= 4.5;
                    else score += (c == '๊' || c == '๋') ? 1.4 : 2.5;
                }
                else if (c == 'ๆ')
                {
                    thaiChars++;
                    score += (IsThaiChar(prev) || prev == ' ') ? 1.0 : -2.0;
                }
                else if (c == 'ฯ' || c == '฿' || (c >= '๐' && c <= '๙'))
                {
                    thaiChars++;
                    score -= (IsThaiConsonant(prev) && IsThaiConsonant(next)) ? 2.5 : 0.2;
                }
                else if (IsAsciiLetter(c))
                {
                    score -= 1.2;
                }
                else
                {
                    if (IsThaiChar(prev) && IsThaiChar(next)) score -= 2.5;
                }
            }
            return thaiChars == 0 ? -100 : score;
        }

        static double ScoreEnglish(string s)
        {
            double score = 0;
            int letters = 0;
            int wordLen = 0, wordVowels = 0, wordUpper = 0, wordLower = 0;

            for (int i = 0; i <= s.Length; i++)
            {
                char c = i < s.Length ? s[i] : ' ';
                if (IsAsciiLetter(c))
                {
                    letters++;
                    bool isUpper = (c >= 'A' && c <= 'Z');
                    if (isUpper) wordUpper++; else wordLower++;
                    if (IsEnglishVowel(c)) wordVowels++;

                    if (wordLen > 0 && isUpper && wordLower > 0)
                        score -= 3.0;
                    else
                        score += 1.8;

                    wordLen++;
                }
                else
                {
                    if (wordLen > 0)
                    {
                        if (wordLen >= 2)
                            score += wordVowels > 0 ? 1.2 : (wordLen >= 4 ? -2.5 : -0.5);
                        if (wordLen >= 3 && wordUpper == wordLen)
                            score -= 1.5;
                        if (wordLen >= 2 && wordLower >= wordLen - 1)
                            score += 0.6;

                        wordLen = 0; wordVowels = 0; wordUpper = 0; wordLower = 0;
                    }

                    if (i < s.Length && !char.IsWhiteSpace(c))
                    {
                        if (IsThaiChar(c))
                        {
                            score -= 3.5;
                        }
                        else
                        {
                            char prev = i > 0 ? s[i - 1] : '\0';
                            char next = i + 1 < s.Length ? s[i + 1] : '\0';
                            if (IsAsciiLetter(prev) && IsAsciiLetter(next) && c != '\'' && c != '-')
                                score -= 4.0;
                            else if ((c == '\'' || c == '-' || c == '.' || c == ',' || c == ']' || c == '[' || c == ';' || c == '/') &&
                                     (IsAsciiLetter(prev) || IsAsciiLetter(next)))
                            {
                                bool normalApostrophe = (c == '\'' && IsAsciiLetter(prev) && IsAsciiLetter(next));
                                bool normalEndPunct = ((c == '.' || c == ',' || c == '?' || c == '!') && IsAsciiLetter(prev) && (next == '\0' || char.IsWhiteSpace(next)));
                                if (!normalApostrophe && !normalEndPunct)
                                    score -= 3.2;
                            }
                            else if (char.IsDigit(c) && (IsAsciiLetter(prev) || IsAsciiLetter(next)))
                            {
                                score -= 2.5;
                            }
                        }
                    }
                }
            }
            return letters == 0 ? -100 : score;
        }

        // Executes the live fix silently in the active window:
        // copy selection (or Ctrl+A if none), run smart segment + typo fix, paste back,
        // turn off CapsLock if on, and align keyboard layout. No toast popup.
        static bool busy;

        public static void RunInForeground(InputHook hook)
        {
            if (busy) return;
            busy = true;
            if (hook != null) hook.Paused = true;
            try
            {
                string prevClip = null;
                bool hadClipText = false;
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        prevClip = Clipboard.GetText();
                        hadClipText = true;
                    }
                }
                catch { }

                // 1) Try copying current selection first
                uint seq = Native.GetClipboardSequenceNumber();
                KeyCombo.Tap(Keys.LControlKey, Keys.C);
                bool copied = WaitClipboardChange(seq, 140);

                // 2) If nothing was selected, select all in the input field and copy
                if (!copied)
                {
                    KeyCombo.Tap(Keys.LControlKey, Keys.A);
                    Thread.Sleep(45);
                    seq = Native.GetClipboardSequenceNumber();
                    KeyCombo.Tap(Keys.LControlKey, Keys.C);
                    copied = WaitClipboardChange(seq, 160);
                }

                string text = null;
                if (copied)
                {
                    try { if (Clipboard.ContainsText()) text = Clipboard.GetText(); }
                    catch { }
                }

                if (string.IsNullOrEmpty(text)) return;

                var result = Fix(text);
                if (!result.Changed) return;

                try
                {
                    Clipboard.SetText(result.FixedText);
                }
                catch (Exception ex)
                {
                    Log.Write("fix language clipboard set failed: " + ex.Message);
                    return;
                }

                Thread.Sleep(35);
                KeyCombo.Tap(Keys.LControlKey, Keys.V);
                Thread.Sleep(110);

                // Turn off CapsLock if it was accidentally left on
                if ((Native.GetKeyState((int)Keys.Capital) & 1) != 0)
                {
                    KeyCombo.Tap(Keys.Capital);
                }

                // Switch keyboard layout if it doesn't match the fixed text's target language
                if (result.TargetLayout != TargetLayout.None)
                {
                    IntPtr fg = Native.GetForegroundWindow();
                    uint pid;
                    uint tid = fg != IntPtr.Zero ? Native.GetWindowThreadProcessId(fg, out pid) : 0;
                    IntPtr hkl = Native.GetKeyboardLayout(tid);
                    int primaryLang = ((int)hkl.ToInt64()) & 0x3FF;
                    bool isThai = (primaryLang == 0x1E);
                    if ((result.TargetLayout == TargetLayout.Thai && !isThai) ||
                        (result.TargetLayout == TargetLayout.English && isThai))
                    {
                        KeyCombo.Tap(Keys.LWin, Keys.Space);
                    }
                }

                // Restore the user's previous clipboard text
                if (hadClipText && prevClip != null)
                {
                    try { Clipboard.SetText(prevClip); } catch { }
                }
            }
            catch (Exception ex)
            {
                Log.Write("fix language failed: " + ex.Message);
            }
            finally
            {
                if (hook != null) hook.Paused = false;
                busy = false;
            }
        }

        static bool WaitClipboardChange(uint beforeSeq, int timeoutMs)
        {
            int waited = 0;
            while (waited < timeoutMs)
            {
                Thread.Sleep(15);
                waited += 15;
                if (Native.GetClipboardSequenceNumber() != beforeSeq) return true;
            }
            return Native.GetClipboardSequenceNumber() != beforeSeq;
        }
    }
}
