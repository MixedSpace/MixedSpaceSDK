using System;

namespace MixedSpace
{
    /// <summary>
    /// 连续定位的平台无关调度策略，时间由调用方传入，无 Unity 生命周期依赖，可在各平台复用和测试。
    /// Platform-neutral scheduling policy for continuous localization.
    /// Time is supplied by the caller so this class has no Unity lifecycle dependency
    /// and can be reused and unit tested on every supported platform.
    /// </summary>
    public sealed class MixedSpaceLocalizationScheduler
    {
        private const int MaxEmptyFrameRetries = 3;
        private int m_EmptyFrameRetries;

        public bool BurstActive { get; private set; }

        public float LastRunTime { get; private set; }

        public float BurstStartTime { get; private set; }

        public void SetBurst(bool enabled, float currentTime)
        {
            if (enabled)
                BurstStartTime = currentTime;

            m_EmptyFrameRetries = 0;
            BurstActive = enabled;
        }

        public bool ShouldStopBurst(
            int localizationSuccessCount,
            int successLimit,
            float currentTime,
            float timeLimit)
        {
            if (!BurstActive)
                return false;

            bool reachedSuccessLimit = localizationSuccessCount >= Math.Max(0, successLimit);
            bool reachedTimeLimit = currentTime - BurstStartTime >= Math.Max(0f, timeLimit);
            return reachedSuccessLimit || reachedTimeLimit;
        }

        public bool ShouldRun(float currentTime, float interval, bool taskRunning, bool paused)
        {
            if (taskRunning || paused)
                return false;

            float safeInterval = Math.Max(0f, interval);
            return BurstActive || m_EmptyFrameRetries > 0 || currentTime - LastRunTime >= safeInterval;
        }

        public void MarkRunStarted(float currentTime)
        {
            LastRunTime = currentTime;
        }

        // Only a tracked, empty capture can bypass the interval on the next tick.
        internal void CompleteCycle(bool retryEmptyFrame)
        {
            m_EmptyFrameRetries = retryEmptyFrame && !BurstActive && m_EmptyFrameRetries < MaxEmptyFrameRetries
                ? m_EmptyFrameRetries + 1
                : 0;
        }

        public void Reset()
        {
            m_EmptyFrameRetries = 0;
            BurstActive = false;
            BurstStartTime = 0f;
            LastRunTime = 0f;
        }
    }
}
