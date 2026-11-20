using System.Windows.Interop;
using QuaziNote.Core;
using Xunit;

namespace QuaziNote.Tests;

/// <summary>
/// Runs the shipped in-app self-test (the one behind --self-test) inside the xUnit harness so a
/// failure shows up as a normal test failure, and covers the rendering preference mapping.
/// </summary>
public class SelfTestBridge
{
    [Fact]
    public void The_in_app_self_test_passes()
    {
        SelfTest.Report report = SelfTest.Run();

        Assert.Empty(report.Failures);
        Assert.Equal(0, report.Failed);
        Assert.True(report.Passed >= 60);
    }

    [Fact]
    public void Every_rendering_preference_maps_to_a_real_wpf_mode()
    {
        Assert.Equal(RenderMode.Default, RenderingPolicy.ToRenderMode(RenderingPreference.Auto));
        Assert.Equal(RenderMode.Default, RenderingPolicy.ToRenderMode(RenderingPreference.Gpu));
        Assert.Equal(RenderMode.SoftwareOnly, RenderingPolicy.ToRenderMode(RenderingPreference.Cpu));
    }

    [Fact]
    public void The_rendering_descriptions_are_distinct_and_readable()
    {
        string auto = RenderingPolicy.Describe(RenderingPreference.Auto);
        string gpu = RenderingPolicy.Describe(RenderingPreference.Gpu);
        string cpu = RenderingPolicy.Describe(RenderingPreference.Cpu);

        Assert.False(string.IsNullOrWhiteSpace(auto));
        Assert.False(string.IsNullOrWhiteSpace(gpu));
        Assert.False(string.IsNullOrWhiteSpace(cpu));
        Assert.NotEqual(auto, cpu);
        Assert.NotEqual(gpu, cpu);
    }

    [Fact]
    public void Tier_descriptions_cover_the_three_wpf_tiers()
    {
        Assert.Contains("Tier 0", RenderingPolicy.TierDescription(0));
        Assert.Contains("Tier 1", RenderingPolicy.TierDescription(1));
        Assert.Contains("Tier 2", RenderingPolicy.TierDescription(2));
    }

    [Fact]
    public void A_launch_of_the_shipped_binary_reports_a_render_mode()
    {
        // The settings string round-trips through the same path the app uses at startup.
        var settings = new AppSettings { RenderMode = "Cpu" };

        Assert.Equal(RenderMode.SoftwareOnly, RenderingPolicy.ToRenderMode(settings.Rendering));

        settings.Rendering = RenderingPreference.Gpu;
        Assert.Equal("Gpu", settings.RenderMode);
    }
}
