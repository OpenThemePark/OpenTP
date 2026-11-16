namespace OpenTP.Simulation.Animation;

/// <summary>Explicit caller-owned raw allocations, NOT an asset/layout binding.
/// Descriptor headers and flag targets are exact identities, not arbitrary mapped pointers.
/// Capacities describe backing allocations; native counts must fit them.</summary>
public sealed record NativeAnimationSectionDomain(
    IReadOnlyList<uint> Descriptors, uint Resource, uint Owner,
    uint FlagRecords, uint FlagRecordCapacity, uint Selections, uint SelectionCapacity,
    uint PrimaryRecords, uint PrimaryCapacity, uint SecondaryRecords, uint SecondaryCapacity,
    IReadOnlyList<uint> FlagTargets);

/// <summary>00409b79 JMP 004defa0: marks raw channel targets and selected owner records.
/// No allocation, ownership transfer, callback, floating arithmetic, frame update or queue advance.
/// Returns void, as recovered by REA; incidental native EAX is not a duration.</summary>
public static class NativeAnimationSectionCore
{
    public static void Apply(NativeAnimationRequestImage image,uint descriptor,uint resource,NativeAnimationSectionDomain domain)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(domain);
        // Preflight rejects unsafe/null/stale identities and alias layouts BEFORE any write.
        // The native original assumes valid allocations; this bounded port does not reproduce AVs.
        if (descriptor==0 || resource==0 || !domain.Descriptors.Contains(descriptor) || resource!=domain.Resource)
            throw new NotSupportedException("Section/resource outside admitted allocation identities");
        var ranges=new List<(ulong Start,ulong End)>();
        void Allocation(uint p,ulong length)
        {
            if(length==0)return;
            if(p==0 || length>int.MaxValue || (ulong)p+length>uint.MaxValue)
                throw new NotSupportedException("Invalid animation allocation");
            if(ranges.Any(r=>(ulong)p<r.End && (ulong)p+length>r.Start))
                throw new NotSupportedException("Overlapping section metadata/target allocations");
            // Read the last cell as well as the first; image is contiguous and DWORD-addressable.
            _=image.Read(p);_=image.Read((uint)((ulong)p+length-4));
            ranges.Add((p,(ulong)p+length));
        }
        foreach(uint p in domain.Descriptors.Distinct())Allocation(p,0x3c);
        Allocation(resource,8);Allocation(domain.Owner,0x78);
        Allocation(domain.FlagRecords,(ulong)domain.FlagRecordCapacity*0x40);
        // At least a DWORD for the image's width-aware accessor, even for one ushort.
        Allocation(domain.Selections,domain.SelectionCapacity==0 ? 0 : Math.Max(4UL,(ulong)domain.SelectionCapacity*2));
        Allocation(domain.PrimaryRecords,(ulong)domain.PrimaryCapacity*0xa0);
        Allocation(domain.SecondaryRecords,(ulong)domain.SecondaryCapacity*0x58);
        foreach(uint p in domain.FlagTargets.Distinct())Allocation(p,4);
        uint owner=image.Read(resource+4);
        if(owner!=domain.Owner)throw new NotSupportedException("Stale resource owner");
        uint channels=image.Read16(descriptor+0x12), count=image.Read16(descriptor+0x1a);
        uint records=image.Read(descriptor+0x2c), selections=image.Read(descriptor+0x38);
        uint split=image.Read16(owner+0x44),total=image.Read16(owner+0x42);
        if(channels>domain.FlagRecordCapacity || (channels!=0 && records!=domain.FlagRecords) ||
            (selections!=0 && (selections!=domain.Selections || count>domain.SelectionCapacity)) ||
            split>domain.PrimaryCapacity || total<split || total-split>domain.SecondaryCapacity ||
            image.Read(owner+0x70)!=domain.PrimaryRecords || image.Read(owner+0x74)!=domain.SecondaryRecords)
            throw new NotSupportedException("Section counts/pointers outside admitted backing allocations");
        uint Record(uint index)
        {
            if(index>=total)throw new NotSupportedException("Selection outside owner record count");
            return index<split ? domain.PrimaryRecords+index*0xa0 : domain.SecondaryRecords+(index-split)*0x58;
        }
        for(uint i=0;i<channels;i++)
            if(!domain.FlagTargets.Contains(image.Read(records+i*0x40+0x3c)))
                throw new NotSupportedException("Stale/unadmitted channel target");
        bool search=(image.Read(resource)&4)!=0;
        if(selections!=0 && !search)
            for(uint i=0;i<count;i++)_=Record(image.Read16(selections+i*2));

        // 004defc8..004df007. Reload per-record flags as the native instructions do.
        for(uint i=0;i<channels;i++)
        {
            uint cursor=records+i*0x40+4,target=image.Read(cursor+0x38);
            uint value=image.Read(target)|0x40000;
            image.Write(target,value);
            if((image.Read(cursor)&0x1000)!=0){value|=0x200000;image.Write(target,value);}
            if((image.Read(cursor)&0x10000)!=0)image.Write(target,image.Read(target)|0x400000);
            if((image.Read(cursor)&0x289)!=0)image.Write(target,image.Read(target)|0x100000);
        }
        if(selections==0)return;
        for(uint i=0;i<count;i++)
        {
            uint selected=image.Read16(selections+i*2);
            uint target=0;
            if(!search)target=Record(selected);
            else for(uint j=0;j<total;j++)
            {
                uint candidate=Record(j);
                if(image.Read16(candidate+0x50)==selected){target=candidate;break;}
            }
            // Search misses and high-bit records are intentionally unchanged by native code.
            if(target!=0 && (image.Read(target)&0x80000000)==0)
                image.Write(target,image.Read(target)|0x10);
        }
    }
}
