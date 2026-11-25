using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Download.Clients.Deezer.Queue
{
    /// <summary>
    /// MusicBrainz IDs taken from the album Lidarr grabbed, written into the downloaded files
    /// so the import matches the album Lidarr asked for.
    /// </summary>
    public class MusicBrainzTags
    {
        public string ArtistId { get; init; }
        public string ReleaseGroupId { get; init; }
        public string ReleaseId { get; init; }

        // (medium number, position on medium) -> recording ID
        public IReadOnlyDictionary<(int Medium, int Position), string> RecordingIds { get; init; }

        /// <summary>
        /// Builds the tags for a grab. Release and recording IDs are only included when the
        /// monitored release has the same track count as the Deezer album; otherwise they would
        /// pin the import to a release whose tracklist doesn't match the files.
        /// </summary>
        public static MusicBrainzTags FromRemoteAlbum(RemoteAlbum remoteAlbum, int deezerTrackCount)
        {
            var album = remoteAlbum?.Albums?.FirstOrDefault();
            if (album == null)
                return null;

            var tags = new MusicBrainzTags
            {
                ArtistId = remoteAlbum.Artist?.ForeignArtistId,
                ReleaseGroupId = album.ForeignAlbumId,
            };

            var release = album.AlbumReleases?.Value?.FirstOrDefault(r => r.Monitored);
            if (release == null || release.TrackCount != deezerTrackCount)
                return tags;

            var recordingIds = new Dictionary<(int, int), string>();
            foreach (var track in release.Tracks?.Value ?? new())
            {
                if (track.MediumNumber > 0 && track.AbsoluteTrackNumber > 0 && !string.IsNullOrEmpty(track.ForeignRecordingId))
                    recordingIds[(track.MediumNumber, track.AbsoluteTrackNumber)] = track.ForeignRecordingId;
            }

            return new MusicBrainzTags
            {
                ArtistId = tags.ArtistId,
                ReleaseGroupId = tags.ReleaseGroupId,
                ReleaseId = release.ForeignReleaseId,
                RecordingIds = recordingIds,
            };
        }

        public void WriteTo(string path, int discNumber, int trackNumber)
        {
            using var file = TagLib.File.Create(path);

            if (discNumber > 0)
                file.Tag.Disc = (uint)discNumber;

            if (!string.IsNullOrEmpty(ArtistId))
            {
                file.Tag.MusicBrainzArtistId = ArtistId;
                file.Tag.MusicBrainzReleaseArtistId = ArtistId;
            }

            if (!string.IsNullOrEmpty(ReleaseGroupId))
                file.Tag.MusicBrainzReleaseGroupId = ReleaseGroupId;

            if (!string.IsNullOrEmpty(ReleaseId))
                file.Tag.MusicBrainzReleaseId = ReleaseId;

            // Picard convention, which Lidarr reads: the recording ID goes in "MusicBrainz Track Id"
            if (RecordingIds != null && RecordingIds.TryGetValue((discNumber, trackNumber), out var recordingId))
                file.Tag.MusicBrainzTrackId = recordingId;

            file.Save();
        }
    }
}
