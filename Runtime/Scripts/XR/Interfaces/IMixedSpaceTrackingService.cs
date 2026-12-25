namespace MixedSpace.XR
{
    public interface ITrackingStatus
    {
        int LocalizationAttemptCount { get; }
        int LocalizationSuccessCount { get; }
        /// <summary>0–3；首次成功立即为 3，随后按保留时间衰减，不表示需要累计三次成功。</summary>
        int TrackingQuality { get; }
    }

    public interface IMixedSpaceTrackingService
    {
        ITrackingStatus TrackingStatus { get; }

        void Ingest(MixedSpaceTrackingSignal signal);

        void Reset();
    }

    /// <summary>
    /// 单帧的聚合跟踪输入；策略依赖计数而非提供器结果对象，避免耦合引擎输出表示。
    /// Aggregate tracking input for one frame. Tracking policy depends on counts,
    /// not provider result objects, which keeps the policy independent of the
    /// localization engine's output representation.
    /// </summary>
    public sealed class MixedSpaceTrackingSignal
    {
        public MixedSpaceTrackingSignal(
            MixedSpaceTrackingSnapshot platform,
            int attemptedProviders,
            int successfulProviders)
        {
            if (attemptedProviders < 0)
                throw new System.ArgumentOutOfRangeException(nameof(attemptedProviders));
            if (successfulProviders < 0 || successfulProviders > attemptedProviders)
                throw new System.ArgumentOutOfRangeException(nameof(successfulProviders));

            Platform = platform;
            AttemptedProviders = attemptedProviders;
            SuccessfulProviders = successfulProviders;
        }

        public MixedSpaceTrackingSnapshot Platform { get; }
        public int AttemptedProviders { get; }
        public int SuccessfulProviders { get; }
    }
}
