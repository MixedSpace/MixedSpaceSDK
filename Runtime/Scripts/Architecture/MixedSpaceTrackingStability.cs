using System;

namespace MixedSpace.XR
{
    internal enum MixedSpaceTrackingChange
    {
        None,
        Stabilized,
        Degraded
    }

    /// <summary>
    /// 首个成功观测立即进入有效状态；质量保持 0–3 的取值，无新观测的保留间隔每推进一次下降一级。
    /// The first successful observation activates tracking immediately. Quality stays in the 0–3 range;
    /// silent retention intervals lower it one step per advance.
    /// </summary>
    internal sealed class MixedSpaceTrackingStability
    {
        private const int FullQuality = 3;
        private readonly float m_RetentionSeconds;
        private float m_LastObservationTime;
        private bool m_IsStable;

        public MixedSpaceTrackingStability(float retentionSeconds)
        {
            if (float.IsNaN(retentionSeconds) ||
                float.IsInfinity(retentionSeconds) ||
                retentionSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(retentionSeconds),
                    "Tracking retention must be finite and non-negative.");
            }
            m_RetentionSeconds = retentionSeconds;
        }

        public int Score { get; private set; }

        public MixedSpaceTrackingChange Advance(
            bool hasAnyAttempt,
            int successfulObservations,
            float now)
        {
            if (successfulObservations < 0)
                throw new ArgumentOutOfRangeException(nameof(successfulObservations));
            if (float.IsNaN(now) || float.IsInfinity(now))
                throw new ArgumentOutOfRangeException(nameof(now));
            if (!hasAnyAttempt)
                return MixedSpaceTrackingChange.None;

            if (successfulObservations > 0)
            {
                m_LastObservationTime = now;
                Score = FullQuality;
                if (m_IsStable)
                    return MixedSpaceTrackingChange.None;
                m_IsStable = true;
                return MixedSpaceTrackingChange.Stabilized;
            }

            if (!m_IsStable || now - m_LastObservationTime <= m_RetentionSeconds)
                return MixedSpaceTrackingChange.None;

            m_LastObservationTime = now;
            Score = Math.Max(Score - 1, 0);
            if (Score > 0)
                return MixedSpaceTrackingChange.None;

            m_IsStable = false;
            return MixedSpaceTrackingChange.Degraded;
        }

        public void Clear()
        {
            Score = 0;
            m_LastObservationTime = 0f;
            m_IsStable = false;
        }
    }

    /// <summary>
    /// 仅检测平台质量从正数变成零的边沿；启动即为零不算丢失，须先可用。
    /// Detects only the positive-to-zero platform-quality edge. Starting at zero
    /// is not a loss; quality must first become available.
    /// </summary>
    internal sealed class MixedSpacePlatformAvailability
    {
        private bool m_WasAvailable;

        public bool Observe(int quality)
        {
            if (quality > 0)
            {
                m_WasAvailable = true;
                return false;
            }

            // 仅零值表示丢失；未定义的负质量值不触发状态转换。
            // Only zero signals loss; undefined negative quality values do not trigger a transition.
            if (quality != 0)
                return false;
            if (!m_WasAvailable)
                return false;
            m_WasAvailable = false;
            return true;
        }

        public void Clear() => m_WasAvailable = false;
    }
}
