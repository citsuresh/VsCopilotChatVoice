#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace VsCopilotChatVoice.Capture
{
    // Housekeeping for the controller's temporary recordings. The recording is deleted in a finally block, but a
    // hard-killed or console-closed controller never runs it, so the next recording sweeps up old leftovers.
    internal static class RecordingHygiene
    {
        internal const string FilePrefix = "vcv-record-";
        internal const string FileExtension = ".wav";
        private static int diagnosticFailures;
        internal static int DiagnosticFailures => Volatile.Read(ref diagnosticFailures);

        // Longest recording (30 s) plus the longest transcription (600 s) is well under this, so a file that is still
        // in use by another running controller is never old enough to be swept.
        internal static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

        // Deletes only files named exactly like a controller recording (prefix, 32 hex digits, .wav) whose last write is
        // older than the limit. Returns how many were deleted; failed cleanup is reported without recording paths.
        internal static int SweepStale(string directory, DateTime utcNow, TimeSpan staleAfter)
        {
            int deleted = 0;
            string[] candidates;
            try { candidates = Directory.GetFiles(directory, FilePrefix + "*" + FileExtension); }
            catch (IOException error) { ReportFailure("Stale recording enumeration", error); return 0; }
            catch (UnauthorizedAccessException error) { ReportFailure("Stale recording enumeration", error); return 0; }
            foreach (string path in candidates)
            {
                if (!IsRecordingName(Path.GetFileName(path))) continue;
                try
                {
                    if (utcNow - File.GetLastWriteTimeUtc(path) <= staleAfter) continue;
                    File.Delete(path);
                    deleted++;
                }
                catch (IOException error) { ReportFailure("Stale recording deletion", error); }
                catch (UnauthorizedAccessException error) { ReportFailure("Stale recording deletion", error); }
            }

            return deleted;
        }

        internal static void ReportFailure(string operation, Exception error) =>
            ReportDiagnostic(operation + " failed: " + error.GetType().Name + ".");

        internal static void ReportDiagnostic(string message)
        {
            try { Console.Error.WriteLine(message); }
            catch (Exception)
            {
                Interlocked.Increment(ref diagnosticFailures);
                try { Trace.TraceError("External cleanup diagnostic unavailable."); }
                catch (Exception) { Interlocked.Increment(ref diagnosticFailures); }
            }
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
