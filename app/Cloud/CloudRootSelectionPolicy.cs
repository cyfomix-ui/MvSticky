using System;
using System.Collections.Generic;
using System.Linq;
namespace MvSticky.Cloud;
internal sealed record CloudRootSelectionScore(string RootId,string ManifestFileId,bool Complete,int ManifestEntries,int ResolvedNotes,long Generation,DateTime UpdatedAtUtc,DateTime? ManifestModifiedTimeUtc);
internal static class CloudRootSelectionPolicy
{
 internal static int Compare(CloudRootSelectionScore x,CloudRootSelectionScore y){var complete=y.Complete.CompareTo(x.Complete);if(complete!=0)return complete;var generation=y.Generation.CompareTo(x.Generation);if(generation!=0)return generation;var updated=y.UpdatedAtUtc.CompareTo(x.UpdatedAtUtc);if(updated!=0)return updated;var modified=Nullable.Compare(y.ManifestModifiedTimeUtc,x.ManifestModifiedTimeUtc);if(modified!=0)return modified;var count=y.ManifestEntries.CompareTo(x.ManifestEntries);if(count!=0)return count;var manifest=string.CompareOrdinal(x.ManifestFileId,y.ManifestFileId);if(manifest!=0)return manifest;return string.CompareOrdinal(x.RootId,y.RootId);}
 internal static CloudRootSelectionScore Select(IEnumerable<CloudRootSelectionScore> candidates)=>candidates.OrderBy(x=>x,Comparer<CloudRootSelectionScore>.Create(Compare)).First();
}
