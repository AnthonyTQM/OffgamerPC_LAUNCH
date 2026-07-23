using System;

namespace OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Models
{
    public class DownloadProgressEventArgs : EventArgs
    {
        public string FixId { get; }
        public int ProgressPercentage { get; }
        public long BytesReceived { get; }
        public long TotalBytes { get; }

        public DownloadProgressEventArgs(string fixId, int progressPercentage, long bytesReceived, long totalBytes)
        {
            FixId = fixId;
            ProgressPercentage = progressPercentage;
            BytesReceived = bytesReceived;
            TotalBytes = totalBytes;
        }
    }
}
