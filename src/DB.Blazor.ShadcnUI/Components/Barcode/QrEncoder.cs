using System.Globalization;
using System.Text;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A dependency-free QR Code encoder (ISO/IEC 18004). It supports versions 1–40, all four error
/// correction levels, numeric/alphanumeric/byte segments, Reed–Solomon error correction, all eight
/// data masks and the format/version information blocks.
/// </summary>
/// <remarks>
/// The implementation follows the usual QR construction pipeline: choose the smallest version that
/// fits, encode one segment, split the data into the version's RS blocks, interleave the codewords,
/// draw the function patterns, select the lowest-penalty mask, and finally add the quiet zone.
/// The encoder is internal; the public surface is <see cref="Barcode"/> and
/// <see cref="BarcodeType.QrCode"/>.
/// </remarks>
internal static class QrEncoder
{
    private const string AlphanumericCharset = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    /// <summary>Encodes <paramref name="value"/> into a module matrix including the quiet zone.</summary>
    /// <param name="value">The payload; numeric, alphanumeric or UTF-8 byte mode is selected automatically.</param>
    /// <param name="errorCorrection">The Reed–Solomon error correction level.</param>
    /// <param name="requestedVersion">A version in 1–40, or 0 to select the smallest fitting version.</param>
    /// <param name="quietZoneModules">The requested quiet zone; QR enforces a minimum of four modules.</param>
    /// <returns>The finished matrix, quiet zone included.</returns>
    /// <exception cref="ArgumentException">The value is empty or does not fit the requested version.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The version is outside 1–40.</exception>
    internal static BarcodeMatrix Encode(
        string value,
        QrErrorCorrection errorCorrection,
        int requestedVersion,
        int quietZoneModules)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length == 0)
        {
            throw new ArgumentException("QR Code requires a non-empty value.", nameof(value));
        }

        if (requestedVersion is < 0 or > 40)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requestedVersion),
                requestedVersion,
                "QR version must be 0 (auto) or between 1 and 40.");
        }

        if (!Enum.IsDefined(errorCorrection))
        {
            throw new ArgumentException("Unsupported QR error correction level.", nameof(errorCorrection));
        }

        var mode = DetectMode(value);
        var version = SelectVersion(value, mode, errorCorrection, requestedVersion);
        var dataCodewords = BuildDataCodewords(value, mode, version, errorCorrection);
        var allCodewords = AddErrorCorrection(dataCodewords, version, errorCorrection);
        var modules = BuildMatrix(allCodewords, version, errorCorrection);

        return new BarcodeMatrix(AddQuietZone(modules, Math.Max(4, quietZoneModules)));
    }

    private enum QrMode
    {
        Numeric,
        Alphanumeric,
        Byte,
    }

    private static QrMode DetectMode(string value)
    {
        if (value.All(static ch => ch is >= '0' and <= '9'))
        {
            return QrMode.Numeric;
        }

        return value.All(static ch => AlphanumericCharset.IndexOf(ch) >= 0)
            ? QrMode.Alphanumeric
            : QrMode.Byte;
    }

    private static int SelectVersion(
        string value,
        QrMode mode,
        QrErrorCorrection errorCorrection,
        int requestedVersion)
    {
        var start = requestedVersion == 0 ? 1 : requestedVersion;
        var end = requestedVersion == 0 ? 40 : requestedVersion;
        var payloadBits = PayloadBitLength(value, mode);
        var characterCount = mode == QrMode.Byte ? Encoding.UTF8.GetByteCount(value) : value.Length;

        for (var version = start; version <= end; version++)
        {
            var countBits = CharacterCountBits(mode, version);
            if (characterCount >= 1 << countBits)
            {
                continue;
            }

            var capacityBits = GetDataCodewords(version, errorCorrection) * 8;
            if (4 + countBits + payloadBits <= capacityBits)
            {
                return version;
            }
        }

        throw new ArgumentException(
            requestedVersion == 0
                ? "The value is too long for a QR code at the selected error correction level."
                : $"The value does not fit QR version {requestedVersion} at the selected error correction level.",
            nameof(value));
    }

    private static int PayloadBitLength(string value, QrMode mode)
    {
        if (mode == QrMode.Numeric)
        {
            return (10 * (value.Length / 3)) + ((value.Length % 3) switch
            {
                2 => 7,
                1 => 4,
                _ => 0,
            });
        }

        return mode == QrMode.Alphanumeric
            ? (11 * (value.Length / 2)) + ((value.Length % 2) * 6)
            : (Encoding.UTF8.GetByteCount(value) * 8) + (UsesUtf8Eci(value) ? 12 : 0);
    }

    private static bool UsesUtf8Eci(string value) => value.Any(static ch => ch > 0x7F);

    private static int CharacterCountBits(QrMode mode, int version)
    {
        var group = version <= 9 ? 0 : version <= 26 ? 1 : 2;

        return mode switch
        {
            QrMode.Numeric => group switch { 0 => 10, 1 => 12, _ => 14 },
            QrMode.Alphanumeric => group switch { 0 => 9, 1 => 11, _ => 13 },
            _ => group switch { 0 => 8, _ => 16 },
        };
    }

    private static int ModeIndicator(QrMode mode) => mode switch
    {
        QrMode.Numeric => 0b0001,
        QrMode.Alphanumeric => 0b0010,
        _ => 0b0100,
    };

    private static byte[] BuildDataCodewords(
        string value,
        QrMode mode,
        int version,
        QrErrorCorrection errorCorrection)
    {
        var capacityBits = GetDataCodewords(version, errorCorrection) * 8;
        var bits = new List<bool>(capacityBits);

        // Non-ASCII byte payloads are UTF-8 encoded; an ECI 26 designator tells decoders so.
        if (mode == QrMode.Byte && UsesUtf8Eci(value))
        {
            AppendBits(bits, 0b0111, 4);
            AppendBits(bits, 26, 8);
        }

        AppendBits(bits, ModeIndicator(mode), 4);

        switch (mode)
        {
            case QrMode.Numeric:
                AppendBits(bits, value.Length, CharacterCountBits(mode, version));
                for (var i = 0; i < value.Length; i += 3)
                {
                    var length = Math.Min(3, value.Length - i);
                    var group = int.Parse(
                        value.AsSpan(i, length),
                        NumberStyles.None,
                        CultureInfo.InvariantCulture);
                    AppendBits(bits, group, length == 3 ? 10 : length == 2 ? 7 : 4);
                }

                break;

            case QrMode.Alphanumeric:
                AppendBits(bits, value.Length, CharacterCountBits(mode, version));
                for (var i = 0; i < value.Length; i += 2)
                {
                    var first = AlphanumericCharset.IndexOf(value[i]);
                    if (i + 1 < value.Length)
                    {
                        var second = AlphanumericCharset.IndexOf(value[i + 1]);
                        AppendBits(bits, (first * 45) + second, 11);
                    }
                    else
                    {
                        AppendBits(bits, first, 6);
                    }
                }

                break;

            default:
                var bytes = Encoding.UTF8.GetBytes(value);
                AppendBits(bits, bytes.Length, CharacterCountBits(mode, version));
                foreach (var valueByte in bytes)
                {
                    AppendBits(bits, valueByte, 8);
                }

                break;
        }

        if (bits.Count > capacityBits)
        {
            throw new ArgumentException(
                "The value does not fit the selected QR version.",
                nameof(value));
        }

        // Terminator (up to four zero bits), then pad to a codeword boundary.
        for (var i = 0; i < 4 && bits.Count < capacityBits; i++)
        {
            bits.Add(false);
        }

        while (bits.Count % 8 != 0)
        {
            bits.Add(false);
        }

        var result = new byte[capacityBits / 8];
        for (var i = 0; i < bits.Count; i++)
        {
            if (bits[i])
            {
                result[i >> 3] |= (byte)(1 << (7 - (i & 7)));
            }
        }

        // Pad codewords alternate 0xEC / 0x11 as required by the specification.
        for (int i = bits.Count / 8, pad = 0; i < result.Length; i++, pad++)
        {
            result[i] = (byte)(pad % 2 == 0 ? 0xEC : 0x11);
        }

        return result;
    }

    private static void AppendBits(List<bool> bits, int value, int length)
    {
        for (var i = length - 1; i >= 0; i--)
        {
            bits.Add(((value >> i) & 1) != 0);
        }
    }

    private static byte[] AddErrorCorrection(
        byte[] dataCodewords,
        int version,
        QrErrorCorrection errorCorrection)
    {
        var errorCorrectionIndex = (int)errorCorrection;
        var rawCodewords = GetNumRawDataModules(version) / 8;
        var blockCount = BlockCounts[errorCorrectionIndex][version];
        var blockEccLength = EccCodewordsPerBlock[errorCorrectionIndex][version];
        var shortBlockCount = blockCount - (rawCodewords % blockCount);
        var shortBlockLength = rawCodewords / blockCount;

        var blocks = new byte[blockCount][];
        var divisor = ReedSolomonComputeDivisor(blockEccLength);

        for (int i = 0, dataIndex = 0; i < blockCount; i++)
        {
            var dataLength = shortBlockLength - blockEccLength + (i < shortBlockCount ? 0 : 1);
            var data = new byte[dataLength];
            Array.Copy(dataCodewords, dataIndex, data, 0, dataLength);
            dataIndex += dataLength;

            var block = new byte[shortBlockLength + 1];
            Array.Copy(data, block, data.Length);

            var ecc = ReedSolomonComputeRemainder(data, divisor);

            // ECC is right-aligned in every block, so short blocks have one zero padding byte
            // between their data and their ECC; the interleaver skips exactly that byte.
            Array.Copy(ecc, 0, block, block.Length - ecc.Length, ecc.Length);
            blocks[i] = block;
        }

        var result = new byte[rawCodewords];
        for (int i = 0, resultIndex = 0; i < blocks[0].Length; i++)
        {
            for (var j = 0; j < blocks.Length; j++)
            {
                // Short blocks have one padding byte at this index; skip it.
                if (i != shortBlockLength - blockEccLength || j >= shortBlockCount)
                {
                    result[resultIndex] = blocks[j][i];
                    resultIndex++;
                }
            }
        }

        return result;
    }

    private static byte[] ReedSolomonComputeDivisor(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;

        var root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < result.Length; j++)
            {
                result[j] = (byte)ReedSolomonMultiply(result[j], root);
                if (j + 1 < result.Length)
                {
                    result[j] ^= result[j + 1];
                }
            }

            root = ReedSolomonMultiply(root, 0x02);
        }

        return result;
    }

    private static byte[] ReedSolomonComputeRemainder(byte[] data, byte[] divisor)
    {
        var result = new byte[divisor.Length];
        foreach (var value in data)
        {
            var factor = value ^ result[0];
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[^1] = 0;

            for (var i = 0; i < result.Length; i++)
            {
                result[i] ^= (byte)ReedSolomonMultiply(divisor[i], factor);
            }
        }

        return result;
    }

    private static int ReedSolomonMultiply(int x, int y)
    {
        var z = 0;
        for (var i = 7; i >= 0; i--)
        {
            z = (z << 1) ^ ((z >> 7) * 0x11D);
            z ^= ((y >> i) & 1) * x;
        }

        return z & 0xFF;
    }

    private static bool[,] BuildMatrix(
        byte[] dataCodewords,
        int version,
        QrErrorCorrection errorCorrection)
    {
        var size = (version * 4) + 17;
        var modules = new bool[size, size];
        var isFunction = new bool[size, size];

        void SetFunction(int x, int y, bool dark)
        {
            modules[y, x] = dark;
            isFunction[y, x] = true;
        }

        void DrawFinder(int centerX, int centerY)
        {
            for (var dy = -4; dy <= 4; dy++)
            {
                for (var dx = -4; dx <= 4; dx++)
                {
                    var x = centerX + dx;
                    var y = centerY + dy;
                    if (x < 0 || x >= size || y < 0 || y >= size)
                    {
                        continue;
                    }

                    var distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    SetFunction(x, y, distance != 2 && distance != 4);
                }
            }
        }

        void DrawAlignment(int centerX, int centerY)
        {
            for (var dy = -2; dy <= 2; dy++)
            {
                for (var dx = -2; dx <= 2; dx++)
                {
                    SetFunction(
                        centerX + dx,
                        centerY + dy,
                        Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }
            }
        }

        void DrawFormatBits(int mask)
        {
            var data = (FormatBits(errorCorrection) << 3) | mask;
            var remainder = data;
            for (var i = 0; i < 10; i++)
            {
                remainder = (remainder << 1) ^ ((remainder >> 9) * 0x537);
            }

            var bits = ((data << 10) | remainder) ^ 0x5412;

            for (var i = 0; i <= 5; i++)
            {
                SetFunction(8, i, GetBit(bits, i));
            }

            SetFunction(8, 7, GetBit(bits, 6));
            SetFunction(8, 8, GetBit(bits, 7));
            SetFunction(7, 8, GetBit(bits, 8));

            for (var i = 9; i < 15; i++)
            {
                SetFunction(14 - i, 8, GetBit(bits, i));
            }

            for (var i = 0; i < 8; i++)
            {
                SetFunction(size - 1 - i, 8, GetBit(bits, i));
            }

            for (var i = 8; i < 15; i++)
            {
                SetFunction(8, size - 15 + i, GetBit(bits, i));
            }

            SetFunction(8, size - 8, true);
        }

        void DrawVersionBits()
        {
            if (version < 7)
            {
                return;
            }

            var remainder = version;
            for (var i = 0; i < 12; i++)
            {
                remainder = (remainder << 1) ^ ((remainder >> 11) * 0x1F25);
            }

            var bits = (version << 12) | remainder;
            for (var i = 0; i < 18; i++)
            {
                var bit = GetBit(bits, i);
                var a = size - 11 + (i % 3);
                var b = i / 3;
                SetFunction(a, b, bit);
                SetFunction(b, a, bit);
            }
        }

        // Timing patterns are drawn first; the finder patterns overwrite their ends.
        for (var i = 0; i < size; i++)
        {
            SetFunction(6, i, i % 2 == 0);
            SetFunction(i, 6, i % 2 == 0);
        }

        DrawFinder(3, 3);
        DrawFinder(size - 4, 3);
        DrawFinder(3, size - 4);

        var alignmentPositions = GetAlignmentPatternPositions(version);
        for (var i = 0; i < alignmentPositions.Length; i++)
        {
            for (var j = 0; j < alignmentPositions.Length; j++)
            {
                if ((i == 0 && j == 0) ||
                    (i == 0 && j == alignmentPositions.Length - 1) ||
                    (i == alignmentPositions.Length - 1 && j == 0))
                {
                    continue;
                }

                DrawAlignment(alignmentPositions[i], alignmentPositions[j]);
            }
        }

        DrawFormatBits(0);
        DrawVersionBits();

        // Place the interleaved codewords in the zig-zag order.
        var bitIndex = 0;
        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
            {
                right = 5;
            }

            for (var vertical = 0; vertical < size; vertical++)
            {
                for (var column = 0; column < 2; column++)
                {
                    var x = right - column;
                    var upward = ((right + 1) & 2) == 0;
                    var y = upward ? size - 1 - vertical : vertical;

                    if (!isFunction[y, x] && bitIndex < dataCodewords.Length * 8)
                    {
                        modules[y, x] = GetBit(dataCodewords[bitIndex >> 3], 7 - (bitIndex & 7));
                        bitIndex++;
                    }
                }
            }
        }

        // Try every mask and keep the one with the lowest penalty.
        var bestMask = 0;
        var lowestPenalty = int.MaxValue;
        for (var mask = 0; mask < 8; mask++)
        {
            ApplyMask(modules, isFunction, mask);
            DrawFormatBits(mask);

            var penalty = GetPenaltyScore(modules, size);
            if (penalty < lowestPenalty)
            {
                lowestPenalty = penalty;
                bestMask = mask;
            }

            ApplyMask(modules, isFunction, mask);
        }

        ApplyMask(modules, isFunction, bestMask);
        DrawFormatBits(bestMask);

        return modules;
    }

    private static int[] GetAlignmentPatternPositions(int version)
    {
        if (version == 1)
        {
            return [];
        }

        var count = (version / 7) + 2;
        var step = version == 32
            ? 26
            : (((version * 4) + (count * 2) + 1) / ((count * 2) - 2)) * 2;

        var result = new int[count];
        result[0] = 6;
        for (int i = result.Length - 1, position = (version * 4) + 17 - 7; i >= 1; i--, position -= step)
        {
            result[i] = position;
        }

        return result;
    }

    private static void ApplyMask(bool[,] modules, bool[,] isFunction, int mask)
    {
        var size = modules.GetLength(0);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (isFunction[y, x])
                {
                    continue;
                }

                var invert = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => ((x / 3) + (y / 2)) % 2 == 0,
                    5 => ((x * y) % 2) + ((x * y) % 3) == 0,
                    6 => ((((x * y) % 2) + ((x * y) % 3)) % 2) == 0,
                    7 => ((((x + y) % 2) + ((x * y) % 3)) % 2) == 0,
                    _ => false,
                };

                if (invert)
                {
                    modules[y, x] = !modules[y, x];
                }
            }
        }
    }

    private static int GetPenaltyScore(bool[,] modules, int size)
    {
        var result = 0;

        // Rows: runs of five or more, plus finder-like 1:1:3:1:1 patterns with a light border.
        for (var y = 0; y < size; y++)
        {
            var runColor = false;
            var runLength = 0;
            var runHistory = new int[7];

            for (var x = 0; x < size; x++)
            {
                if (modules[y, x] == runColor)
                {
                    runLength++;
                    if (runLength == 5)
                    {
                        result += 3;
                    }
                    else if (runLength > 5)
                    {
                        result++;
                    }
                }
                else
                {
                    FinderPenaltyAddHistory(runLength, runHistory, size);
                    if (!runColor)
                    {
                        result += FinderPenaltyCountPatterns(runHistory) * 40;
                    }

                    runColor = modules[y, x];
                    runLength = 1;
                }
            }

            result += FinderPenaltyTerminateAndCount(runColor, runLength, runHistory, size) * 40;
        }

        // Columns: same rules as rows.
        for (var x = 0; x < size; x++)
        {
            var runColor = false;
            var runLength = 0;
            var runHistory = new int[7];

            for (var y = 0; y < size; y++)
            {
                if (modules[y, x] == runColor)
                {
                    runLength++;
                    if (runLength == 5)
                    {
                        result += 3;
                    }
                    else if (runLength > 5)
                    {
                        result++;
                    }
                }
                else
                {
                    FinderPenaltyAddHistory(runLength, runHistory, size);
                    if (!runColor)
                    {
                        result += FinderPenaltyCountPatterns(runHistory) * 40;
                    }

                    runColor = modules[y, x];
                    runLength = 1;
                }
            }

            result += FinderPenaltyTerminateAndCount(runColor, runLength, runHistory, size) * 40;
        }

        // 2x2 blocks of one colour.
        for (var y = 0; y < size - 1; y++)
        {
            for (var x = 0; x < size - 1; x++)
            {
                var color = modules[y, x];
                if (color == modules[y, x + 1] &&
                    color == modules[y + 1, x] &&
                    color == modules[y + 1, x + 1])
                {
                    result += 3;
                }
            }
        }

        // Dark/light balance.
        var darkCount = 0;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (modules[y, x])
                {
                    darkCount++;
                }
            }
        }

        var total = size * size;
        var balance = (Math.Abs((darkCount * 20) - (total * 10)) + total - 1) / total - 1;
        result += balance * 10;

        return result;
    }

    private static void FinderPenaltyAddHistory(int currentRunLength, int[] runHistory, int size)
    {
        if (runHistory[0] == 0)
        {
            currentRunLength += size;
        }

        Array.Copy(runHistory, 0, runHistory, 1, runHistory.Length - 1);
        runHistory[0] = currentRunLength;
    }

    private static int FinderPenaltyTerminateAndCount(
        bool currentRunColor,
        int currentRunLength,
        int[] runHistory,
        int size)
    {
        if (currentRunColor)
        {
            FinderPenaltyAddHistory(currentRunLength, runHistory, size);
            currentRunLength = 0;
        }

        currentRunLength += size;
        FinderPenaltyAddHistory(currentRunLength, runHistory, size);
        return FinderPenaltyCountPatterns(runHistory);
    }

    private static int FinderPenaltyCountPatterns(int[] runHistory)
    {
        var n = runHistory[1];
        var core = n > 0 &&
                   runHistory[2] == n &&
                   runHistory[3] == n * 3 &&
                   runHistory[4] == n &&
                   runHistory[5] == n;

        return ((core && runHistory[0] >= n * 4 && runHistory[6] >= n) ? 1 : 0) +
               ((core && runHistory[6] >= n * 4 && runHistory[0] >= n) ? 1 : 0);
    }

    private static bool[,] AddQuietZone(bool[,] modules, int quietZoneModules)
    {
        var size = modules.GetLength(0);
        var fullSize = size + (quietZoneModules * 2);
        var result = new bool[fullSize, fullSize];

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (modules[y, x])
                {
                    result[y + quietZoneModules, x + quietZoneModules] = true;
                }
            }
        }

        return result;
    }

    private static bool GetBit(int value, int index) => ((value >> index) & 1) != 0;

    private static int FormatBits(QrErrorCorrection errorCorrection) => errorCorrection switch
    {
        QrErrorCorrection.L => 1,
        QrErrorCorrection.M => 0,
        QrErrorCorrection.Q => 3,
        QrErrorCorrection.H => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(errorCorrection)),
    };

    private static int GetDataCodewords(int version, QrErrorCorrection errorCorrection)
    {
        var level = (int)errorCorrection;
        return (GetNumRawDataModules(version) / 8) -
               (EccCodewordsPerBlock[level][version] * BlockCounts[level][version]);
    }

    private static int GetNumRawDataModules(int version)
    {
        var result = ((16 * version) + 128) * version + 64;

        if (version >= 2)
        {
            var alignmentCount = (version / 7) + 2;
            result -= (((25 * alignmentCount) - 10) * alignmentCount) - 55;
            if (version >= 7)
            {
                result -= 36;
            }
        }

        return result;
    }

    // Source: ISO/IEC 18004 tables, laid out as [L, M, Q, H][version]. Index 0 is a sentinel.
    private static readonly int[][] EccCodewordsPerBlock =
    [
        [-1, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
        [-1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28],
        [-1, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
        [-1, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
    ];

    private static readonly int[][] BlockCounts =
    [
        [-1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25],
        [-1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49],
        [-1, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68],
        [-1, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81],
    ];
}
