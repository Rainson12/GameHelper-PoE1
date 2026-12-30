#nullable enable
namespace GameHelper.Detections;

using System;
using System.Collections.Generic;
using GameHelper.Utils;
using GameOffsets.Objects;
using GameOffsets.Objects.FilesStructures;
using static GameOffsets.Objects.FilesStructures.GroundTableOffsets;

// Per-connection read-only catalogue. Never interpret a component's candidate
// reference as a pointer to follow. Only exact rows in this catalogue match.
internal sealed class GroundCatalog
{
    internal readonly record struct Variant(int Row, string Type, float? Size);
    private readonly Dictionary<nint,Variant> variants = new();
    internal int Count => variants.Count;
    internal Variant? Match(nint row) => variants.TryGetValue(row,out var value) ? value : null;

    internal static int CountRows(GroundTableOffsets table, bool types)
    {
        int stride=types ? TypeStride : VariantStride;
        int index=types ? TypeIndexSize : VariantIndexSize;
        if (table.Rows.First<=0 || table.Index.First<=0 || table.Strings<=0 ||
            table.Rows.Last>table.Rows.End || table.Index.Last>table.Index.End) return 0;
        long bytes=table.Rows.TotalElements(1);
        if (bytes<=0 || bytes>stride*4096 || bytes%stride!=0) return 0;
        int count=(int)(bytes/stride);
        return table.Index.TotalElements(1)==count*index ? count : 0;
    }

    private static bool ValidId(string s)
    {
        if (s.Length is <1 or >96) return false;
        foreach (char c in s)
            if (!char.IsAsciiLetterOrDigit(c) && c!='_') return false;
        return true;
    }

    internal static GroundCatalog? Decode(GroundTableOffsets types, byte[] typeRows,
        GroundTableOffsets variants, byte[] rows, Func<nint,string> readId)
    {
        int n=CountRows(types,true), m=CountRows(variants,false);
        if (n<4 || m<n || typeRows.Length!=n*TypeStride || rows.Length!=m*VariantStride) return null;
        var ids=new Dictionary<nint,string>();
        var unique=new HashSet<string>(StringComparer.Ordinal);
        for (int i=0;i<typeRows.Length;i+=TypeStride)
        {
            nint ptr=(nint)BitConverter.ToInt64(typeRows,i);
            if (ptr<=types.Strings || ptr-types.Strings is <8 or >1_000_000 || (ptr&1)!=0) return null;
            string id=readId(ptr);
            if (!ValidId(id) || !unique.Add(id)) return null;
            ids.Add(types.Rows.First+i,id);
        }
        // These are exact PoE1 IDs. The other game's type names and strides differ.
        if (!unique.IsSupersetOf(["Fire","Ice","Lightning","CausticCloud"])) return null;
        var result=new GroundCatalog();
        for (int i=0;i<rows.Length;i+=VariantStride)
        {
            nint ptr=(nint)BitConverter.ToInt64(rows,i+TypeReference);
            if (!ids.TryGetValue(ptr,out var id)) return null;
            float size=BitConverter.ToSingle(rows,i+BaseSize);
            if (!(size>=0 && size<=1500) || size>0 && !float.IsNormal(size)) return null;
            result.variants.Add(variants.Rows.First+i, new(i/VariantStride,id,size==0 ? null : size));
            unique.Remove(id);
        }
        return unique.Count==0 ? result : null;
    }
}

// Incremental lookup runs on the model thread and cannot enable input by itself.
// Session detach releases the cache, even when the next character uses the same PID.
internal sealed class GroundTables
{
    private const string Types="Data/GroundEffectTypes.dat", Effects="Data/GroundEffects.dat";
    private sealed record Source(nint File, string Name, nint Address, GroundTableOffsets Table);
    private SafeMemoryHandle? owner;
    private Source? types, variants;
    private IEnumerator<bool>? scan;
    private long retryAt;
    private GroundCatalog? catalog;

    internal void Clear()
    {
        scan?.Dispose();
        scan=null;
        owner=null;
        types=variants=null;
        catalog=null;
        retryAt=0;
    }

    private static bool Header(SafeMemoryHandle reader, nint file, string name, out Source? source)
    {
        source=null;
        if (!reader.TryReadMemory(file+GroundTableOffsets.RecordTable,out nint ptr) || ptr<=0 ||
            !reader.TryReadMemory(ptr,out GroundTableOffsets table) ||
            GroundCatalog.CountRows(table,name==Types)==0) return false;
        source=new(file,name,ptr,table);
        return true;
    }

    private static bool Current(SafeMemoryHandle reader, Source source) =>
        reader.TryReadMemory(source.File,out FileInfoValueStruct info) && info.Name.Length==source.Name.Length &&
        info.Name.Capacity>=info.Name.Length && reader.ReadStdWString(info.Name)==source.Name &&
        Header(reader,source.File,source.Name,out var same) && same==source;

    internal void Refresh()
    {
        var reader=Core.Process.Handle;
        if (!ReferenceEquals(reader,owner)) Clear();
        if (reader==null || reader.IsClosed || reader.IsInvalid || catalog!=null ||
            Environment.TickCount64<retryAt || !Core.Process.StaticAddresses.TryGetValue("File Root",out nint root)) return;
        owner=reader;
        scan??=Find(reader,root).GetEnumerator();
        if (scan.MoveNext()) return;
        scan.Dispose();
        scan=null;
        retryAt=Environment.TickCount64+10000;
    }

    // Only check live headers when a ground object actually needs a catalogue entry.
    private long checkedFrame=-1;
    internal GroundCatalog.Variant? Match(nint reference)
    {
        if (catalog==null || owner==null || types==null || variants==null ||
            !ReferenceEquals(Core.Process.Handle,owner)) return null;
        if (checkedFrame!=Core.FrameId)
        {
            if (!Current(owner,types) || !Current(owner,variants)) { Clear(); return null; }
            checkedFrame=Core.FrameId;
        }
        return catalog.Match(reference);
    }

    private IEnumerable<bool> Find(SafeMemoryHandle reader,nint address)
    {
        if (!reader.TryReadMemory(address,out nint root) || root<=0) yield break;
        var roots=reader.ReadMemoryArray<LoadedFilesRootObject>(root,LoadedFilesRootObject.TotalCount);
        if (roots.Length!=LoadedFilesRootObject.TotalCount) yield break;
        int inspected=0;
        Source? typeSource=null, effectSource=null;
        foreach (var list in roots)
        {
            var files=list.LoadedFiles;
            if (files.Data.TotalElements(16) is <=0 or >100000) continue;
            foreach (var item in reader.ReadStdBucket<FilesPointerStructure>(files))
            {
                if (++inspected%2048==0) yield return false;
                nint file=item.FilesPointer;
                if (file<=0 || !reader.TryReadMemory(file,out FileInfoValueStruct info) ||
                    info.Name.Capacity<info.Name.Length ||
                    info.Name.Length!=Types.Length && info.Name.Length!=Effects.Length) continue;
                string name=reader.ReadStdWString(info.Name);
                if (name!=Types && name!=Effects || !Header(reader,file,name,out var src)) continue;
                if (name==Types) typeSource=src; else effectSource=src;
                if (typeSource==null || effectSource==null) continue;
                if (!Current(reader,typeSource) || !Current(reader,effectSource)) yield break;
                var a=typeSource.Table;
                var b=effectSource.Table;
                var decoded=GroundCatalog.Decode(a,reader.ReadMemoryArray<byte>(a.Rows.First,(int)a.Rows.TotalElements(1)),
                    b,reader.ReadMemoryArray<byte>(b.Rows.First,(int)b.Rows.TotalElements(1)),reader.ReadUnicodeString);
                if (decoded!=null && Current(reader,typeSource) && Current(reader,effectSource))
                {
                    types=typeSource;
                    variants=effectSource;
                    catalog=decoded;
                    checkedFrame=-1;
                }
                yield break;
            }
        }
    }
}
