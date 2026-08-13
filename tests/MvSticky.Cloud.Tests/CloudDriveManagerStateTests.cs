using MvSticky.Cloud;
using Xunit;

namespace MvSticky.Cloud.Tests;

public sealed class CloudDriveManagerStateTests
{
    private static CloudManagerFileState File(bool drive,bool required=true)=>new(){RelativePath=Guid.NewGuid()+".bin",ExistsOnDrive=drive,Required=required};

    [Fact] public void AllFilesSynced_IsGreenHundredPercent()
    {
        var n=new CloudManagerNoteState{ExistsOnPc=true,DriveJsonExists=true,ManifestContainsNote=true,CloudEnabledOnPc=true,Files=new[]{File(true),File(true)}};
        var state=CloudManagerStateCalculator.Calculate(n);
        Assert.Equal(CloudManagerSyncState.Synced,state);Assert.Equal(100,CloudManagerStateCalculator.Percent(n,state));
    }
    [Fact] public void ThreeOfFive_IsPartialSixtyPercent()
    {
        var n=new CloudManagerNoteState{ExistsOnPc=true,DriveJsonExists=true,ManifestContainsNote=true,CloudEnabledOnPc=true,Files=new[]{File(true),File(true),File(true),File(false),File(false)}};
        var state=CloudManagerStateCalculator.Calculate(n);
        Assert.Equal(CloudManagerSyncState.Partial,state);Assert.Equal(60,CloudManagerStateCalculator.Percent(n,state));
    }
    [Fact] public void RuntimeTransferPreservesPercent()
    {
        var n=new CloudManagerNoteState{ExistsOnPc=true,RuntimeState=CloudManagerSyncState.Transferring,RuntimePercent=43};var state=CloudManagerStateCalculator.Calculate(n);Assert.Equal(43,CloudManagerStateCalculator.Percent(n,state));
    }
    [Fact] public void DriveOnlyNeverBecomesSynced(){Assert.Equal(CloudManagerSyncState.DriveOnly,CloudManagerStateCalculator.Calculate(new(){ExistsOnPc=false,DriveJsonExists=true,ManifestContainsNote=true}));}
    [Fact] public void PcOnlyRemainsPcOnly(){Assert.Equal(CloudManagerSyncState.PcOnly,CloudManagerStateCalculator.Calculate(new(){ExistsOnPc=true,DriveJsonExists=false}));}
    [Fact] public void MissingManifestIsOrphanJson(){Assert.Equal(CloudManagerSyncState.OrphanJson,CloudManagerStateCalculator.Calculate(new(){ExistsOnPc=true,DriveJsonExists=true,ManifestContainsNote=false,CloudEnabledOnPc=true,Files=new[]{File(true)}}));}
    [Fact] public void MissingRequiredMediaIsPartial(){Assert.Equal(CloudManagerSyncState.Partial,CloudManagerStateCalculator.Calculate(new(){ExistsOnPc=true,DriveJsonExists=true,ManifestContainsNote=true,CloudEnabledOnPc=true,Files=new[]{File(true),File(false)}}));}
    [Fact] public void RowExpansionIsExplicit(){var r=new CloudDriveManagerRow{IsNote=true};Assert.False(r.IsExpanded);r.IsExpanded=true;Assert.True(r.IsExpanded);Assert.Equal("▼",r.ExpandGlyph);}
}
