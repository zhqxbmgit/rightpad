using System.Diagnostics;
using System.Net;

namespace Rightpad.Receiver;

internal readonly record struct PhoneBatteryReport(ulong Nonce, byte Model, bool LeftHand, byte? Percent);

internal sealed record PhoneBatteryReading(byte Model, byte? Percent, long OfferedAt);

internal sealed class PhoneBatteryLevels
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMilliseconds(2500);
    private const int MaxAttempts = 3;
    private sealed class Phone
    {
        public long LastSeen, RequestedAt;
        public ulong? RequestedNonce;
        public int Attempts;
        public bool Pending;
        public PhoneBatteryReading? Reading;

        public void Reset()
        {
            Attempts = 0;
            Pending = false;
            Reading = null;
            // A duplicate of the last requested probe cannot reopen a cancelled request.
        }
    }

    private readonly object gate = new();
    private readonly Dictionary<IPEndPoint, Phone> phones = new();
    private Phone? left, right;
    private bool active;

    public void SetOverviewActive(bool value, bool refresh = false)
    {
        lock (gate)
        {
            if (active == value && !(active && refresh)) return;
            active = value;
            left = right = null;
            foreach (var phone in phones.Values) phone.Reset();
        }
    }

    public bool ShouldRequest(IPEndPoint peer, ulong nonce, long now)
    {
        lock (gate)
        {
            if (!active) return false;
            if (!phones.TryGetValue(peer, out var phone))
            {
                if (phones.Count >= 16)
                {
                    var oldest = phones.MinBy(pair => pair.Value.LastSeen);
                    oldest.Value.Reset();
                    phones.Remove(oldest.Key);
                }
                phones.Add(peer, phone = new());
            }
            else if (Stopwatch.GetElapsedTime(phone.LastSeen, now) >= Lifetime) phone.Reset();
            phone.LastSeen = now;
            if (phone.Reading is not null || phone.RequestedNonce == nonce || phone.Attempts >= MaxAttempts)
                return false;
            phone.Attempts++;
            phone.RequestedNonce = nonce;
            phone.RequestedAt = now;
            phone.Pending = true;
            return true;
        }
    }

    public void Receive(IPEndPoint peer, PhoneBatteryReport report, long now)
    {
        lock (gate)
        {
            if (!active || !phones.TryGetValue(peer, out var phone) || !phone.Pending ||
                phone.RequestedNonce != report.Nonce || Stopwatch.GetElapsedTime(phone.RequestedAt, now) >= Lifetime) return;
            phone.Pending = false;
            phone.Reading = new(report.Model, report.Percent, phone.RequestedAt);
            if (left == phone) left = null;
            if (right == phone) right = null;
            bool leftCard = report.Model switch { 1 => false, 2 => true, _ => report.LeftHand };
            ref var slot = ref (leftCard ? ref left : ref right);
            if (slot?.Reading is null || phone.RequestedAt >= slot.Reading.OfferedAt) slot = phone;
        }
    }

    public (PhoneBatteryReading? Left, PhoneBatteryReading? Right) Read(long now)
    {
        lock (gate) return (ConnectedReading(left, now), ConnectedReading(right, now));
    }

    private static PhoneBatteryReading? ConnectedReading(Phone? phone, long now) =>
        phone is not null && Stopwatch.GetElapsedTime(phone.LastSeen, now) < Lifetime ? phone.Reading : null;
}
