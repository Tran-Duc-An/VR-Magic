using System;
using UnityEngine;
using UnityEngine.Networking;

namespace LHAN.Tracking
{
    public sealed class CrankHttpSource : ITrackingSource
    {
        [Serializable]
        private sealed class CrankPayload
        {
            public float rpm = 0, cadence = 0, revolutions = 0;
        }

        private readonly string url;
        private UnityWebRequest request;
        private UnityWebRequestAsyncOperation operation;
        private double nextRequest, lastResponse, lastRevolutionTime, lastPoll, requestStarted;
        private float lastRevolutions, rpm;
        private bool hasRevolution, disposed;

        public CrankHttpSource(string url) { this.url = url; }
        public string Url => url;
        /// <summary>The app answered within the last second.</summary>
        public bool Connected => lastResponse > 0 && lastPoll - lastResponse <= 1.0;
        public string DisplayName => "Crank HTTP";
        public TrackingSourceKind Kind => TrackingSourceKind.CrankHttp;
        public TrackingChannels Channels => TrackingChannels.Crank;
        public SourceStatus Status { get; private set; } = SourceStatus.Stopped;
        public string StatusDetail { get; private set; } = "";

        public void Start()
        {
            disposed = false;
            Status = SourceStatus.Running;
            StatusDetail = url;
            nextRequest = 0;
            lastResponse = lastRevolutionTime = lastPoll = 0;
            rpm = lastRevolutions = 0;
            hasRevolution = false;
        }

        public void Poll(double now, TrackingSnapshot snapshot)
        {
            if (Status != SourceStatus.Running) return;
            var dt = lastPoll <= 0 ? 0 : Math.Max(0, now - lastPoll);
            lastPoll = now;
            if (operation != null && !operation.isDone && now - requestStarted > 0.5)
                request?.Abort();
            if (operation != null && operation.isDone)
            {
                if (request.result == UnityWebRequest.Result.Success && TryParseJson(request.downloadHandler.text, now, out var value))
                {
                    rpm = Mathf.Max(0, value.rpm);
                    if (value.hasRevolutions)
                    {
                        if (!hasRevolution)
                        {
                            lastRevolutions = value.revolutions;
                            lastRevolutionTime = now;
                            hasRevolution = true;
                        }
                        else if (now - lastRevolutionTime >= 1.0)
                        {
                            var delta = value.revolutions - lastRevolutions;
                            if (delta >= 0) rpm = delta * 60f / (float)(now - lastRevolutionTime);
                            lastRevolutions = value.revolutions;
                            lastRevolutionTime = now;
                        }
                    }
                    lastResponse = now;
                    StatusDetail = "Connected";
                }
                else StatusDetail = "Crank response unavailable.";
                request.Dispose();
                request = null;
                operation = null;
            }
            if (request == null && now >= nextRequest)
            {
                nextRequest = now + 0.05;
                try
                {
                    request = UnityWebRequest.Get(url);
                    request.timeout = 1;
                    operation = request.SendWebRequest();
                    requestStarted = now;
                }
                catch (Exception exception)
                {
                    request?.Dispose();
                    request = null;
                    operation = null;
                    StatusDetail = exception.Message;
                }
            }
            if (lastResponse <= 0 || now - lastResponse <= 1.0)
            {
                snapshot.Crank = new LegCrankFrame { Timestamp = now, Rpm = rpm, Revolutions = hasRevolution ? lastRevolutions : float.NaN, Valid = lastResponse > 0 };
            }
            else
            {
                rpm = Mathf.Max(0, rpm - 60f * (float)dt);
                snapshot.Crank = new LegCrankFrame { Timestamp = now, Rpm = rpm, Revolutions = hasRevolution ? lastRevolutions : float.NaN, Valid = true };
                StatusDetail = "NO CRANK";
            }
        }

        public static bool TryParseJson(string json, double now, out CrankValue value)
        {
            value = default;
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                var payloadJson = FindObjectProperty(json, "data") ?? FindObjectProperty(json, "crank") ?? json;
                var data = JsonUtility.FromJson<CrankPayload>(payloadJson);
                if (data == null) return false;
                var rate = data.rpm > 0 ? data.rpm : data.cadence;
                value = new CrankValue(rate, data.revolutions, data.revolutions > 0);
                return rate > 0 || data.revolutions > 0 || data.rpm == 0 || data.cadence == 0;
            }
            catch { return false; }
        }

        private static string FindObjectProperty(string json, string propertyName)
        {
            for (var i = 0; i < json.Length; i++)
            {
                if (json[i] != '"') continue;
                var nameStart = i + 1;
                var cursor = nameStart;
                var escaped = false;
                while (cursor < json.Length)
                {
                    if (escaped) escaped = false;
                    else if (json[cursor] == '\\') escaped = true;
                    else if (json[cursor] == '"') break;
                    cursor++;
                }
                if (cursor >= json.Length) return null;
                var isTarget = cursor - nameStart == propertyName.Length &&
                    string.CompareOrdinal(json, nameStart, propertyName, 0, propertyName.Length) == 0;
                var valueStart = cursor + 1;
                while (valueStart < json.Length && char.IsWhiteSpace(json[valueStart])) valueStart++;
                if (isTarget && valueStart < json.Length && json[valueStart] == ':')
                {
                    valueStart++;
                    while (valueStart < json.Length && char.IsWhiteSpace(json[valueStart])) valueStart++;
                    if (valueStart < json.Length && json[valueStart] == '{')
                    {
                        var end = FindObjectEnd(json, valueStart);
                        return end >= 0 ? json.Substring(valueStart, end - valueStart + 1) : null;
                    }
                }
                i = cursor;
            }
            return null;
        }

        private static int FindObjectEnd(string json, int start)
        {
            var depth = 0;
            var inString = false;
            var escaped = false;
            for (var i = start; i < json.Length; i++)
            {
                var character = json[i];
                if (inString)
                {
                    if (escaped) escaped = false;
                    else if (character == '\\') escaped = true;
                    else if (character == '"') inString = false;
                    continue;
                }
                if (character == '"') inString = true;
                else if (character == '{') depth++;
                else if (character == '}' && --depth == 0) return i;
            }
            return -1;
        }

        public void Stop()
        {
            request?.Abort();
            request?.Dispose();
            request = null;
            operation = null;
            Status = SourceStatus.Stopped;
        }

        public void Dispose()
        {
            if (disposed) return;
            Stop();
            disposed = true;
        }

        public struct CrankValue
        {
            public readonly float rpm, revolutions;
            public readonly bool hasRevolutions;
            public CrankValue(float rpm, float revolutions, bool hasRevolutions)
            {
                this.rpm = rpm; this.revolutions = revolutions; this.hasRevolutions = hasRevolutions;
            }
        }
    }
}
