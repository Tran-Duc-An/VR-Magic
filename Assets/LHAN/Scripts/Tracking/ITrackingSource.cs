using System;

namespace LHAN.Tracking
{
    public interface ITrackingSource : IDisposable
    {
        string DisplayName { get; }
        TrackingSourceKind Kind { get; }
        TrackingChannels Channels { get; }
        SourceStatus Status { get; }
        string StatusDetail { get; }
        void Start();
        void Stop();
        void Poll(double now, TrackingSnapshot snapshot);
    }
}
