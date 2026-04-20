using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Ude;
using FishNovel.Models;

namespace FishNovel.Services
{
    public static class BookManager
    {
        private static FileStream? _fileStream;
        private static Book? _currentBook;
        private static Encoding _currentEncoding = Encoding.UTF8;
        private static readonly Stack<long> _pageStartHistory = new Stack<long>();
        private static readonly List<ChapterItem> _chapters = new List<ChapterItem>();
        private static string? _chapterIndexedFilePath;
        private static long _currentBytePosition = 0;
        private static long _pageStartPosition = 0;
        private static readonly string EncodingLogPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "encoding-debug.log");

        private static void LogEncoding(string filePath, string message)
        {
            try
            {
                File.AppendAllText(
                    EncodingLogPath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {filePath} | {message}{Environment.NewLine}",
                    Encoding.UTF8);
            }
            catch
            {
                // Ignore logging failures.
            }
        }

        private static bool IsUtf8Sample(byte[] buffer, int length, out int tailTrimmedBytes)
        {
            tailTrimmedBytes = 0;
            if (length <= 0) return true;

            // Sampling may end in the middle of a UTF-8 multi-byte sequence.
            // Try trimming up to 3 tail bytes to avoid false negatives.
            for (int trim = 0; trim <= 3; trim++)
            {
                int testLength = length - trim;
                if (testLength <= 0) break;

                try
                {
                    _ = new UTF8Encoding(false, true).GetString(buffer, 0, testLength);
                    tailTrimmedBytes = trim;
                    return true;
                }
                catch
                {
                    // Continue trying with more tail bytes trimmed.
                }
            }

            return false;
        }

        private static Encoding DetectEncoding(string filePath)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            try
            {
                using (FileStream fs = File.OpenRead(filePath))
                {
                    byte[] buffer = new byte[Math.Min(65536, (int)Math.Max(fs.Length, 0))];
                    int read = fs.Read(buffer, 0, buffer.Length);

                    // BOM checks first
                    if (read >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF)
                    {
                        LogEncoding(filePath, "BOM=UTF-8");
                        return Encoding.UTF8;
                    }
                    if (read >= 4 && buffer[0] == 0xFF && buffer[1] == 0xFE && buffer[2] == 0x00 && buffer[3] == 0x00)
                    {
                        LogEncoding(filePath, "BOM=UTF-32LE");
                        return Encoding.UTF32; // UTF-32 LE
                    }
                    if (read >= 2 && buffer[0] == 0xFF && buffer[1] == 0xFE)
                    {
                        LogEncoding(filePath, "BOM=UTF-16LE");
                        return Encoding.Unicode; // UTF-16 LE
                    }
                    if (read >= 2 && buffer[0] == 0xFE && buffer[1] == 0xFF)
                    {
                        LogEncoding(filePath, "BOM=UTF-16BE");
                        return Encoding.BigEndianUnicode; // UTF-16 BE
                    }

                    // Strict UTF-8 validation with tail tolerance for sampling boundaries.
                    if (IsUtf8Sample(buffer, read, out int tailTrimmedBytes))
                    {
                        LogEncoding(filePath, $"StrictUTF8=PASS sampleBytes={read} tailTrim={tailTrimmedBytes}");
                        return Encoding.UTF8;
                    }
                    LogEncoding(filePath, $"StrictUTF8=FAIL sampleBytes={read}");

                    // Ude detector for non-UTF encodings
                    var detector = new CharsetDetector();
                    detector.Feed(buffer, 0, read);
                    detector.DataEnd();

                    if (!string.IsNullOrWhiteSpace(detector.Charset))
                    {
                        try
                        {
                            LogEncoding(filePath, $"Ude={detector.Charset}");
                            return Encoding.GetEncoding(detector.Charset);
                        }
                        catch
                        {
                            LogEncoding(filePath, $"UdeUnsupported={detector.Charset}");
                            // Ignore and continue fallback
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogEncoding(filePath, $"DetectException={ex.GetType().Name}:{ex.Message}");
            }
            
            // Chinese fallback: GB18030 is a superset of GBK.
            LogEncoding(filePath, "Fallback=GB18030");
            return Encoding.GetEncoding("GB18030");
        }

        private static int GetBomLength(string filePath, Encoding encoding)
        {
            try
            {
                byte[] preamble = encoding.GetPreamble();
                if (preamble.Length == 0) return 0;
                byte[] header = new byte[preamble.Length];
                using FileStream fs = File.OpenRead(filePath);
                int read = fs.Read(header, 0, header.Length);
                if (read != preamble.Length) return 0;
                for (int i = 0; i < preamble.Length; i++)
                {
                    if (header[i] != preamble[i]) return 0;
                }
                return preamble.Length;
            }
            catch
            {
                return 0;
            }
        }

        private static bool IsChapterLine(string line)
        {
            string trimmed = line.Trim();
            if (trimmed.Length < 3 || trimmed.Length > 80) return false;

            // Match forms like: "第123章", "第一二三章", with optional trailing title text.
            return Regex.IsMatch(
                trimmed,
                @"^(?:#+\s*)?第\s*[0-9０-９零〇一二三四五六七八九十百千万两壹贰叁肆伍陆柒捌玖拾佰仟]+\s*章(?:\s*[：:、.\-—_·]\s*.*|\s+.*)?$");
        }

        private static void BuildChapterIndexIfNeeded()
        {
            if (_currentBook == null || string.IsNullOrWhiteSpace(_currentBook.FilePath)) return;
            if (_chapterIndexedFilePath == _currentBook.FilePath && _chapters.Count > 0) return;

            _chapters.Clear();
            _chapterIndexedFilePath = _currentBook.FilePath;

            try
            {
                int bomLength = GetBomLength(_currentBook.FilePath, _currentEncoding);
                long bytePos = bomLength;
                int lineBreakBytes = _currentEncoding.GetByteCount("\n");

                using FileStream fs = new FileStream(_currentBook.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using StreamReader reader = new StreamReader(fs, _currentEncoding, true);

                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (IsChapterLine(line))
                    {
                        _chapters.Add(new ChapterItem { Title = line.Trim(), Position = bytePos });
                    }
                    bytePos += _currentEncoding.GetByteCount(line) + lineBreakBytes;
                }
            }
            catch
            {
                // Keep chapter list empty if indexing fails.
            }

            if (_chapters.Count == 0)
            {
                _chapters.Add(new ChapterItem { Title = "开头", Position = 0 });
            }
        }

        public static IReadOnlyList<ChapterItem> GetChapters()
        {
            BuildChapterIndexIfNeeded();
            return _chapters;
        }

        public static void JumpToPosition(long position)
        {
            if (_fileStream == null) return;
            if (position < 0) position = 0;
            if (position > _fileStream.Length) position = _fileStream.Length;

            _currentBytePosition = position;
            _pageStartPosition = position;
            _pageStartHistory.Clear();
        }

        private static string ReadPageFromPosition(long startPosition, int charCount, bool trackHistory)
        {
            if (_fileStream == null || _currentBook == null || charCount <= 0) return string.Empty;

            if (startPosition < 0) startPosition = 0;
            if (startPosition > _fileStream.Length) startPosition = _fileStream.Length;

            _fileStream.Position = startPosition;
            _pageStartPosition = startPosition;
            if (trackHistory)
            {
                if (_pageStartHistory.Count == 0 || _pageStartHistory.Peek() != startPosition)
                {
                    _pageStartHistory.Push(startPosition);
                }
            }

            Decoder decoder = _currentEncoding.GetDecoder();
            byte[] byteBuffer = new byte[4096];
            char[] charBuffer = new char[charCount];
            char[] singleCharBuffer = new char[1];
            int totalChars = 0;
            bool endedByLineBreak = false;

            while (totalChars < charCount && _fileStream.Position < _fileStream.Length && !endedByLineBreak)
            {
                int bytesRead = _fileStream.Read(byteBuffer, 0, byteBuffer.Length);
                if (bytesRead <= 0) break;

                int chunkOffset = 0;
                while (chunkOffset < bytesRead && totalChars < charCount)
                {
                    decoder.Convert(
                        byteBuffer,
                        chunkOffset,
                        bytesRead - chunkOffset,
                        singleCharBuffer,
                        0,
                        1,
                        false,
                        out int bytesUsed,
                        out int charsUsed,
                        out _);

                    if (bytesUsed == 0 && charsUsed == 0)
                    {
                        // Need more bytes to complete current character.
                        break;
                    }

                    chunkOffset += bytesUsed;

                    if (charsUsed == 0) continue;

                    char ch = singleCharBuffer[0];

                    // CRLF text should terminate at LF; ignore CR itself.
                    if (ch == '\r') continue;
                    if (ch == '\n')
                    {
                        endedByLineBreak = true;
                        break;
                    }

                    charBuffer[totalChars++] = ch;
                }

                // Push unread bytes back so next page starts at the exact byte boundary.
                int unreadBytes = bytesRead - chunkOffset;
                if (unreadBytes > 0)
                {
                    _fileStream.Position -= unreadBytes;
                }

                if (chunkOffset == 0 && _fileStream.Position < _fileStream.Length)
                {
                    // Safety guard for malformed bytes to avoid infinite loops.
                    _fileStream.Position += 1;
                }
            }

            _currentBytePosition = _fileStream.Position;
            _currentBook.CurrentPosition = _currentBytePosition;
            _currentBook.Progress = _fileStream.Length == 0 ? 1.0 : (double)_currentBytePosition / _fileStream.Length;
            ConfigManager.Save();

            if (totalChars == 0)
            {
                return _currentBytePosition >= _fileStream.Length ? "--- 已到文件末尾 ---" : string.Empty;
            }

            return new string(charBuffer, 0, totalChars).Replace("\r", "").Replace("\n", " ");
        }

        public static void OpenBook(Book book)
        {
            CloseBook();
            if (!File.Exists(book.FilePath)) return;

            _currentBook = book;
            _fileStream = new FileStream(book.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            
            _currentEncoding = DetectEncoding(book.FilePath);
            LogEncoding(book.FilePath, $"Selected={_currentEncoding.WebName}");
            _pageStartHistory.Clear();

            _currentBytePosition = book.CurrentPosition;
            if (_currentBytePosition < 0) _currentBytePosition = 0;
            if (_currentBytePosition > _fileStream.Length) _currentBytePosition = _fileStream.Length;
            _pageStartPosition = _currentBytePosition;

            BuildChapterIndexIfNeeded();
        }

        public static void CloseBook()
        {
            _fileStream?.Dispose();
            _fileStream = null;
            _currentBook = null;
            _currentEncoding = Encoding.UTF8;
            _pageStartHistory.Clear();
            _chapters.Clear();
            _chapterIndexedFilePath = null;
            _currentBytePosition = 0;
            _pageStartPosition = 0;
        }

        public static string ReadNext(int charCount)
        {
            if (_fileStream == null || _currentBook == null) return string.Empty;
            return ReadPageFromPosition(_currentBytePosition, charCount, true);
        }

        public static string ReadPrevious(int charCount)
        {
            if (_fileStream == null || _currentBook == null) return string.Empty;

            if (_pageStartHistory.Count > 1)
            {
                // Remove current page start and go to the previous one.
                _pageStartHistory.Pop();
                long previousStart = _pageStartHistory.Peek();
                return ReadPageFromPosition(previousStart, charCount, false);
            }

            // If we don't have enough history (e.g. right after chapter jump),
            // avoid jumping to file start unexpectedly.
            long fallbackStart = _pageStartPosition > 0 ? _pageStartPosition : 0;
            return ReadPageFromPosition(fallbackStart, charCount, false);
        }

        public static string ReadCurrentRefresh(int charCount)
        {
            if (_fileStream == null || _currentBook == null) return string.Empty;
            return ReadPageFromPosition(_pageStartPosition, charCount, false);
        }
    }
}
