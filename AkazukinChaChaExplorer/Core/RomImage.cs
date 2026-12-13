using System.Security.Cryptography;
using System.Text;

namespace AkazukinChaChaExplorer.Core;

/// <summary>The headerless HiROM image (README 2 / 3).</summary>
public sealed class RomImage
{
    public byte[] Data { get; }
    public string Path { get; }
    public bool HadCopierHeader { get; }
    public string Md5 { get; }
    public string InternalTitle { get; }
    private readonly int cpuBase;

    private RomImage(byte[] data, string path, bool header, int cpuBase, int titleOffset)
    {
        Data = data;
        Path = path;
        HadCopierHeader = header;
        this.cpuBase = cpuBase;
        Md5 = Convert.ToHexString(MD5.HashData(data)).ToLowerInvariant();
        InternalTitle = titleOffset + 21 <= data.Length
            ? Encoding.ASCII.GetString(data, titleOffset, 21).TrimEnd(' ', '\0')
            : "";
    }

    public static RomImage Load(string path, RomConfig cfg)
    {
        var data = File.ReadAllBytes(path);
        bool header = false;
        if (data.Length % 0x8000 == 0x200)
        {
            data = data[0x200..];
            header = true;
        }
        if (data.Length != cfg.Size)
            throw new InvalidDataException($"Unexpected ROM size 0x{data.Length:X} (want 0x{cfg.Size:X}).");
        var title = Encoding.ASCII.GetString(data, cfg.TitleOffset, cfg.Title.Length);
        if (title != cfg.Title)
            throw new InvalidDataException($"Internal title is '{title}', not '{cfg.Title}'.");
        return new RomImage(data, path, header, cfg.CpuBase, cfg.TitleOffset);
    }

    public int Length => Data.Length;
    public byte this[int offset] => Data[offset];

    public int Word(int at) => Data[at] | (Data[at + 1] << 8);
    public int Long(int at) => Data[at] | (Data[at + 1] << 8) | (Data[at + 2] << 16);

    public int ToCpu(int offset) => offset + cpuBase;
    public static int ToFile(int cpu) => cpu & 0x3FFFFF;

    public ReadOnlySpan<byte> Slice(int offset, int length)
    {
        if (offset < 0) offset = 0;
        if (offset > Data.Length) offset = Data.Length;
        length = Math.Max(0, Math.Min(length, Data.Length - offset));
        return new ReadOnlySpan<byte>(Data, offset, length);
    }
}
