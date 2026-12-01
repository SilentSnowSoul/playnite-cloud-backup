using System;
using PlayniteCloudBackup.Core;
using Xunit;

public class WebDavParseTests
{
    [Fact]
    public void ParsePropfind_lists_files_with_metadata_and_skips_collections()
    {
        var xml = string.Join(Environment.NewLine,
            "<?xml version=\"1.0\" encoding=\"utf-8\" ?>",
            "<D:multistatus xmlns:D=\"DAV:\">",
            "  <D:response>",
            "    <D:href>/dav/playnite-backup/</D:href>",
            "    <D:propstat><D:prop>",
            "      <D:resourcetype><D:collection/></D:resourcetype>",
            "    </D:prop></D:propstat>",
            "  </D:response>",
            "  <D:response>",
            "    <D:href>/dav/playnite-backup/playnite_20261101.zip</D:href>",
            "    <D:propstat><D:prop>",
            "      <D:displayname>playnite_20261101.zip</D:displayname>",
            "      <D:getcontentlength>1048576</D:getcontentlength>",
            "      <D:getlastmodified>Sun, 01 Nov 2026 08:30:00 GMT</D:getlastmodified>",
            "    </D:prop></D:propstat>",
            "  </D:response>",
            "</D:multistatus>");

        var entries = WebDavBackupStore.ParsePropfind(xml);

        var entry = Assert.Single(entries);
        Assert.Equal("playnite_20261101.zip", entry.Name);
        Assert.Equal(1048576, entry.Size);
        Assert.Equal(2026, entry.LastModifiedUtc.Year);
        Assert.Equal(11, entry.LastModifiedUtc.Month);
    }
}
