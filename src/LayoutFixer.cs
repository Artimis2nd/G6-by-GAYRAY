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
        EnCapsFix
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

    // Converts accidentally mistyped Thai/English text (Kedmanee <-> US QWERTY) and CapsLock mistakes.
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

        public static FixResult Fix(string text)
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

            // Evaluate the original text's naturalness in its dominant script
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
                    // ASCII punctuation glued inside Thai words is usually a bad mapping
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

                    // Mid-word uppercase after lowercase (like "xyPsk" or "hELLO") is a strong signal of wrong layout or CapsLock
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
                        // All-caps long word penalty so CapsLock-fix beats all-caps English
                        if (wordLen >= 3 && wordUpper == wordLen)
                            score -= 1.5;
                        // Normal lowercase / TitleCase bonus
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
                            // Punctuation or digit glued between ASCII letters (e.g., "f]v'", "gik0t", "me.sh", "hw-,y")
                            if (IsAsciiLetter(prev) && IsAsciiLetter(next) && c != '\'' && c != '-')
                                score -= 4.0;
                            else if ((c == '\'' || c == '-' || c == '.' || c == ',' || c == ']' || c == '[' || c == ';' || c == '/') &&
                                     (IsAsciiLetter(prev) || IsAsciiLetter(next)))
                            {
                                // Normal apostrophe in contractions ("don't") vs weird Thai-mapped quotes ("'ko", "w'", "]v'")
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

        // Executes the live fix in the active window: copy selection (or Ctrl+A if none), convert, paste,
        // turn off CapsLock if on, and align keyboard layout.
        static bool busy;

        public static void RunInForeground(InputHook hook, Toast toast)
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

                if (string.IsNullOrEmpty(text))
                {
                    if (toast != null) toast.Flash(L.T("ไม่พบข้อความให้แก้ไข", "No text found to fix"));
                    return;
                }

                var result = Fix(text);
                if (!result.Changed)
                {
                    if (toast != null) toast.Flash(L.T("ข้อความถูกต้องอยู่แล้ว", "Text already looks fine"));
                    return;
                }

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
                bool turnedOffCaps = false;
                if ((Native.GetKeyState((int)Keys.Capital) & 1) != 0)
                {
                    KeyCombo.Tap(Keys.Capital);
                    turnedOffCaps = true;
                }

                // Switch keyboard layout if it doesn't match the fixed text's target language
                bool switchedLang = false;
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
                        switchedLang = true;
                    }
                }

                // Restore the user's previous clipboard text so we don't clobber it
                if (hadClipText && prevClip != null)
                {
                    try { Clipboard.SetText(prevClip); } catch { }
                }

                if (toast != null)
                {
                    string msg = DescribeMode(result.Mode);
                    if (turnedOffCaps) msg += L.T(" · ปิด CapsLock", " · CapsLock off");
                    if (switchedLang) msg += L.T(" · สลับภาษาแล้ว", " · layout switched");
                    toast.Flash(msg);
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

        static string DescribeMode(FixMode mode)
        {
            switch (mode)
            {
                case FixMode.EnToTh: return L.T("แก้ภาษาแล้ว (EN → ไทย)", "Fixed layout (EN → TH)");
                case FixMode.EnCapsToTh: return L.T("แก้ภาษาแล้ว (EN+Caps → ไทย)", "Fixed layout (EN+Caps → TH)");
                case FixMode.ThToEn: return L.T("แก้ภาษาแล้ว (ไทย → EN)", "Fixed layout (TH → EN)");
                case FixMode.ThCapsToTh: return L.T("แก้ภาษาแล้ว (CapsLock → ไทย)", "Fixed layout (CapsLock → TH)");
                case FixMode.EnCapsFix: return L.T("แก้ตัวพิมพ์ใหญ่-เล็กแล้ว (CapsLock)", "Fixed CapsLock case");
                default: return L.T("แก้ภาษาแล้ว", "Fixed layout");
            }
        }
    }
}
