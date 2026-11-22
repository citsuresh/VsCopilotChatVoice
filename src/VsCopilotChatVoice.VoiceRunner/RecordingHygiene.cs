#nullable enable
using System;
using System.IO;

namespace VsCopilotChatVoice.VoiceRunner
{
    // Housekeeping for the controller's temporary recordings. The recording is deleted in a finally block, but a
    // hard-killed or console-closed controller never runs it, so the next recording sweeps up old leftovers.
    internal static class RecordingHygiene
    {
        internal const string FilePrefix = "vcv-record-";
        internal const string FileExtension = ".wav";

        // Longest recording (30 s) plus the longest transcription (600 s) is well under this, so a file that is still
        // in use by another running controller is never old enough to be swept.
        internal static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

        // Deletes only files named exactly like a controller recording (prefix, 32 hex digits, .wav) whose last write is
        // older than the limit. Returns how many were deleted; a file that cannot be deleted is left alone.
        internal static int SweepStale(string directory, DateTime utcNow, TimeSpan staleAfter)
        {
            int deleted = 0;
            string[] candidates;
            try { candidates = Directory.GetFiles(directory, FilePrefix + "*" + FileExtension); }
            catch (IOException) { return 0; }
            catch (UnauthorizedAccessException) { return 0; }
            foreach (string path in candidates)
            {
                if (!IsRecordingName(Path.GetFileName(path))) continue;
                try
                {
                    if (utcNow - File.GetLastWriteTimeUtc(path) <= staleAfter) continue;
                    File.Delete(path);
                    deleted++;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            return deleted;
        }

        internal static bool IsRecordingName(string fileName)
        {
            if (fileName.Length != FilePrefix.Length + 32 + FileExtension.Length) return false;
            if (!fileName.StartsWith(FilePrefix, StringComparison.Ordinal) || !fileName.EndsWith(FileExtension, StringComparison.Ordinal)) return false;
            for (int index = FilePrefix.Length; index < FilePrefix.Length + 32; index++)
            {
                char c = fileName[index];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }

            return true;
        }

        // Failures the recording path reports as a lost device. CaptureSession.Dispose raises a TimeoutException when the
        // native audio cleanup is still running, which is the same situation seen from the other side.
        internal static bool IsDeviceFailure(Exception error) =>
            error is InvalidOperationException || error is IOException || error is ObjectDisposedException || error is TimeoutException;
    }
}
