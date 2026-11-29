using NativeUI.Core;
using NativeUI.Media.Animation;
using NativeUI.Tests;

namespace NativeUI.Controls.Tests;

internal static class MediaContextTests
{
    public static void VerifySynchronousUpdatesWithoutTimer()
    {
        MediaContext context = MediaContext.Instance;
        IRenderTimer? previousTimer = context.RenderTimer;
        context.RenderTimer = null;

        using TestPresentationSource source = new();
        try
        {
            int remainingReinvalidations = 12;
            source.OnFrame = () =>
            {
                if (remainingReinvalidations > 0)
                {
                    remainingReinvalidations--;
                    context.InvalidateRender(source);
                }
            };

            context.AddPresentationSource(source);
            context.InvalidateRender(source);

            Assert.Equal(8, source.FrameCount);
        }
        finally
        {
            context.RemovePresentationSource(source);
            context.RenderTimer = previousTimer;
        }
    }

    public static void VerifyFrameOrderAndIdleStop()
    {
        MediaContext context = MediaContext.Instance;
        IRenderTimer? previousTimer = context.RenderTimer;
        TestRenderTimer timer = new();
        context.RenderTimer = timer;

        using TestPresentationSource source = new();
        View root = new();
        TestFrameTarget target = new(root);
        source.SetRoot(root);

        try
        {
            List<string> events = [];
            source.Start();

            using IDisposable rootAttachment = AnimationClock.AttachRoot(root);
            AnimationClock.Add(target);
            target.OnTick = () => events.Add("clock");

            source.OnFrame = () => events.Add("source");
            source.RequestAnimationFrame(_ => events.Add("animation-frame"));
            context.InvalidateRender(source);
            context.BeginInvokeOnRender(() => events.Add("render"));

            Assert.True(timer.IsRunning);
            timer.Fire(TimeSpan.FromMilliseconds(16));

            Assert.Equal(4, events.Count);
            Assert.Equal("animation-frame", events[0]);
            Assert.Equal("clock", events[1]);
            Assert.Equal("source", events[2]);
            Assert.Equal("render", events[3]);

            target.Stop();
            timer.Fire(TimeSpan.FromMilliseconds(32));
            Assert.False(timer.IsRunning);
        }
        finally
        {
            AnimationClock.Remove(target);
            source.Stop();
            context.RenderTimer = previousTimer;
        }
    }

    public static void VerifyReentrantRenderCallbackAndLoopLimit()
    {
        MediaContext context = MediaContext.Instance;
        IRenderTimer? previousTimer = context.RenderTimer;
        TestRenderTimer timer = new();
        context.RenderTimer = timer;

        try
        {
            bool nestedRan = false;
            context.BeginInvokeOnRender(() =>
            {
                context.BeginInvokeOnRender(() => nestedRan = true);
            });

            timer.Fire(TimeSpan.FromMilliseconds(16));
            Assert.True(nestedRan);
            Assert.False(timer.IsRunning);

            int rounds = 0;
            bool isScheduling = true;
            void ScheduleNext()
            {
                rounds++;
                if (isScheduling)
                {
                    context.BeginInvokeOnRender(ScheduleNext);
                }
            }

            context.BeginInvokeOnRender(ScheduleNext);
            bool threw = false;
            try
            {
                timer.Fire(TimeSpan.FromMilliseconds(32));
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            Assert.True(threw);
            Assert.Equal(153, rounds);

            isScheduling = false;
            timer.Fire(TimeSpan.FromMilliseconds(48));
            Assert.False(timer.IsRunning);
        }
        finally
        {
            context.RenderTimer = previousTimer;
        }
    }

    internal sealed class TestRenderTimer : IRenderTimer
    {
        public Action<TimeSpan>? Tick { get; set; }

        public bool IsRunning => Tick is not null;

        public void Fire(TimeSpan frameTime)
        {
            Tick?.Invoke(frameTime);
        }
    }

    private sealed class TestPresentationSource : PresentationSource
    {
        public int FrameCount { get; private set; }

        public Action? OnFrame { get; set; }

        public void SetRoot(UIElement root)
        {
            RootVisual = root;
        }

        public void Start()
        {
            StartRendering();
        }

        public void Stop()
        {
            StopRendering();
        }

        protected override void UpdateFrame()
        {
            FrameCount++;
            OnFrame?.Invoke();
        }
    }

    private sealed class TestFrameTarget(UIElement target) : IFrameTarget
    {
        private bool _isActive = true;

        public UIElement Target { get; } = target;

        public Action? OnTick { get; set; }

        public bool IsActive => _isActive;

        public void Stop()
        {
            _isActive = false;
            AnimationClock.Remove(this);
        }

        public void Tick(double now)
        {
            OnTick?.Invoke();
        }
    }
}
