using System.Runtime.InteropServices;
using GameHelper.Detections;
using GameOffsets.Natives;
using GameOffsets.Objects.Components;
using GameOffsets.Objects.FilesStructures;
using static GameOffsets.Objects.FilesStructures.GroundTableOffsets;

internal static class GroundCatalogChecks
{
    internal static void Run()
    {
        // All addresses in this fixture are synthetic keys. No process memory is read.
        Check(RecordTable == 0x28 && TypeStride == 64 && VariantStride == 219 &&
            TypeIndexSize == 24 && VariantIndexSize == 32 && TypeReference == 0 && BaseSize == 0x28 &&
            Marshal.OffsetOf<GroundTableOffsets>(nameof(GroundTableOffsets.Rows)) == 0 &&
            Marshal.OffsetOf<GroundTableOffsets>(nameof(GroundTableOffsets.Strings)) == 0x18 &&
            Marshal.OffsetOf<GroundTableOffsets>(nameof(GroundTableOffsets.Index)) == 0x20 &&
            Marshal.OffsetOf<GroundEffectOffsets>(nameof(GroundEffectOffsets.Header)) == 0 &&
            Marshal.OffsetOf<GroundEffectOffsets>(nameof(GroundEffectOffsets.Variant)) == 0x28 &&
            Marshal.OffsetOf<GroundEffectOffsets>(nameof(GroundEffectOffsets.Countdown)) == 0x44,
            "PoE1 ground layout changed.");
        CheckHeaders(true);
        CheckHeaders(false);

        string[] names = ["Fire", "Ice", "Lightning", "CausticCloud", "Extra_2"];
        (int Type, float Size)[] variants = [(2, 0), (0, 9.5f), (1, 25), (3, 1500), (1, 48), (4, 8)];
        var types = Table(true, names.Length);
        var effects = Table(false, variants.Length);
        var typeRows = new byte[names.Length * TypeStride];
        var rows = new byte[variants.Length * VariantStride];
        var strings = new Dictionary<nint, string>();
        for (int i = 0; i < names.Length; i++)
        {
            nint address = types.Strings + 8 + i * 256;
            strings.Add(address, names[i]);
            BitConverter.TryWriteBytes(typeRows.AsSpan(i * TypeStride), (long)address);
        }
        for (int i = 0; i < variants.Length; i++)
        {
            int offset = i * VariantStride;
            BitConverter.TryWriteBytes(rows.AsSpan(offset + TypeReference),
                (long)types.Rows.First + variants[i].Type * TypeStride);
            BitConverter.TryWriteBytes(rows.AsSpan(offset + BaseSize), variants[i].Size);
        }

        GroundCatalog? Decode(GroundTableOffsets? t = null, GroundTableOffsets? v = null,
            byte[]? typeData = null, byte[]? data = null) =>
            GroundCatalog.Decode(t ?? types, typeData ?? typeRows, v ?? effects, data ?? rows, p => strings[p]);
        var catalog = Decode() ?? throw new InvalidOperationException("Valid PoE1 ground tables rejected.");
        Check(catalog.Count == variants.Length, "Two variants of one type were merged.");
        for (int i = 0; i < variants.Length; i++)
        {
            nint address = effects.Rows.First + i * VariantStride;
            var (type, size) = variants[i];
            Check(catalog.Match(address) == new GroundCatalog.Variant(i, names[type], size == 0 ? null : size) &&
                catalog.Match(address - 1) == null && catalog.Match(address + 1) == null,
                "Variant identity, size or exact row address lost.");
        }
        Check(catalog.Match(0) == null && catalog.Match(types.Rows.First) == null &&
            catalog.Match(effects.Rows.Last) == null, "A foreign row reference matched.");

        // Matching lengths do not make references from a previous table valid.
        Check(Decode(t: types with { Rows = Vector(0x700000, typeRows.Length) }) == null &&
            Decode(t: types with { Strings = types.Strings + 16 }) == null &&
            Decode(typeData: typeRows[..^1]) == null && Decode(data: rows[..^1]) == null &&
            Decode(t: Table(true, 4)) == null && Decode(v: Table(false, 5)) == null,
            "A stale header or partial table was accepted.");
        var moved = effects with { Rows = Vector(0x700000, rows.Length) };
        Check(Decode(v: moved) is { } next && next.Match(effects.Rows.First) == null &&
            next.Match(moved.Rows.First) is { Row:0, Type:"Lightning", Size:null },
            "A relocated table kept old addresses or invented a size for zero.");

        foreach (nint invalid in new nint[] { 0, types.Strings + 6, types.Strings + 9, types.Strings + 1_000_002 })
        {
            var copy = typeRows.ToArray();
            BitConverter.TryWriteBytes(copy.AsSpan(), (long)invalid);
            Check(Decode(typeData: copy) == null, "Invalid type string address was followed.");
        }
        foreach (string invalid in new[] { "", "Fire", "space here", "a/b", "İce", new string('A', 97) })
        {
            strings[types.Strings + 8 + 4 * 256] = invalid;
            Check(Decode() == null, "Duplicate or malformed ground ID accepted.");
        }
        strings[types.Strings + 8 + 4 * 256] = names[4];
        strings[types.Strings + 8] = "fire";
        Check(Decode() == null, "An exact required type was missing.");
        strings[types.Strings + 8] = names[0];

        foreach (nint invalid in new nint[] { 0, types.Rows.First + 1, types.Rows.Last, types.Rows.First })
        {
            var copy = rows.ToArray();
            // The final case is an exact row but leaves Extra_2 unused.
            BitConverter.TryWriteBytes(copy.AsSpan(5 * VariantStride + TypeReference), (long)invalid);
            Check(Decode(data: copy) == null, "Invalid or incomplete type coverage accepted.");
        }
        foreach (float invalid in new[] { -1f, 1501f, float.Epsilon, float.NaN, float.PositiveInfinity })
        {
            var copy = rows.ToArray();
            BitConverter.TryWriteBytes(copy.AsSpan(VariantStride + BaseSize), invalid);
            Check(Decode(data: copy) == null, "Invalid base size accepted.");
        }

        const string prefix = "Metadata/Effects/Spells/ground_effects/";
        const string visual = prefix+"ClientOnlyGroundEffect", fill = prefix+"FillGroundEffect";
        var fire = new GroundCatalog.Variant(1,"Fire",175);
        var ice = new GroundCatalog.Variant(33,"Ice",250);
        Check(GameDetections.GroundCountdown(ice,visual,0,0) == 0 &&
            GameDetections.GroundCountdown(fire,fill,5.9f,5.9f) == 5.9f &&
            GameDetections.GroundCountdown(fire,visual,3,3) == 3 &&
            GameDetections.GroundCountdown(ice,fill,3,3) == null &&
            GameDetections.GroundCountdown(null,visual,3,3) == null &&
            GameDetections.GroundCountdown(ice with { Row=1 },visual,3,3) == null &&
            GameDetections.GroundCountdown(fire,fill,3,2.95f) == null, "Ground countdown validation failed.");
        foreach (float bad in new[] { -1f, 61f, float.Epsilon, float.NaN, float.PositiveInfinity })
            Check(GameDetections.GroundCountdown(fire,fill,bad,bad) == null, "Invalid countdown accepted.");

        var effect = new GroundEffectOffsets
        {
            Header = new ComponentHeader { EntityPtr = 12, StaticPtr = 34 }, Variant = effects.Rows.First
        };
        Check(GameDetections.SameGround(12, effect, effect) &&
            !GameDetections.SameGround(0, default, default) && !GameDetections.SameGround(13, effect, effect),
            "Ground component ownership ignored.");
        foreach (var recycled in new[]
        {
            effect with { Header = effect.Header with { EntityPtr = 13 } },
            effect with { Header = effect.Header with { StaticPtr = 35 } },
            effect with { Variant = effect.Variant + VariantStride },
            effect with { Variant = 0 },
        })
            Check(!GameDetections.SameGround(12, effect, recycled) && !GameDetections.SameGround(12, recycled, effect),
                "A replaced ground component survived the second observation.");
    }

    private static StdVector Vector(int first, int length) =>
        new() { First = first, Last = first + length, End = first + length };

    private static GroundTableOffsets Table(bool types, int count) => new()
    {
        Rows = Vector(types ? 0x100000 : 0x200000, count * (types ? TypeStride : VariantStride)),
        Strings = types ? 0x300000 : 0x400000,
        Index = Vector(types ? 0x500000 : 0x600000, count * (types ? TypeIndexSize : VariantIndexSize))
    };

    private static void CheckHeaders(bool types)
    {
        int n = types ? 42 : 211;
        var table = Table(types, n);
        Check(GroundCatalog.CountRows(table, types) == n && GroundCatalog.CountRows(table, !types) == 0 &&
            GroundCatalog.CountRows(Table(types, 4096), types) == 4096, "Invalid row or index stride.");
        foreach (var invalid in new[]
        {
            Table(types, 0), Table(types, 4097), table with { Strings = 0 },
            table with { Rows = table.Rows with { First = 0 } },
            table with { Rows = table.Rows with { Last = table.Rows.First - 1 } },
            table with { Rows = table.Rows with { Last = table.Rows.Last - 1 } },
            table with { Rows = table.Rows with { End = table.Rows.Last - 1 } },
            table with { Index = table.Index with { First = 0 } },
            table with { Index = table.Index with { Last = table.Index.Last - 1 } },
            table with { Index = table.Index with { End = table.Index.Last - 1 } },
            table with { Index = Table(types, n + 1).Index }
        })
            Check(GroundCatalog.CountRows(invalid, types) == 0, "Invalid ground header accepted.");
    }

    private static void Check(bool success, string reason)
    {
        if (!success) throw new InvalidOperationException(reason);
    }
}
