using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace QuaziNote.Core;

/// <summary>How QuaziNote should drive WPF's render thread.</summary>
public enum RenderingPreference
{
    /// <summary>Let WPF decide: Direct3D when a usable device exists, otherwise the software rasteriser.</summary>
    Auto,

    /// <summary>Ask WPF for the hardware (Direct3D) path explicitly.</summary>
    Gpu,

    /// <summary>Force the CPU rasteriser (used when a driver misbehaves or for remote sessions).</summary>
    Cpu,
}

public sealed record GraphicsAdapter(string Name, string DriverVersion, string DriverDate)
{
    public override string ToString() => Name;
}

public static class RenderingPolicy
{
    /// <summary>WPF render tier: 0 = software only, 1 = partially accelerated, 2 = fully accelerated.</summary>
    public static int Tier => RenderCapability.Tier >> 16;

    /// <summary>
    /// What WPF is actually doing in this process right now, read back from WPF rather than from our
    /// settings. Default means WPF decides (hardware when available, WARP otherwise); SoftwareOnly
    /// means the fallback was forced.
    /// </summary>
    public static RenderMode CurrentProcessRenderMode => RenderOptions.ProcessRenderMode;

    public static string TierDescription(int tier = -1)
    {
        int value = tier < 0 ? Tier : tier;
        return value switch
        {
            0 => "Tier 0 — software rendering (no usable Direct3D device)",
            1 => "Tier 1 — partially accelerated (Direct3D without bitmap effects)",
            _ => "Tier 2 — fully accelerated (Direct3D)",
        };
    }

    /// <summary>
    /// WPF exposes only two process render modes: Default (Direct3D when the tier allows it, with the
    /// software rasteriser as the built-in fallback) and SoftwareOnly. Auto and Gpu both request the
    /// default path; the diagnostics window reports the render tier and whether a Direct3D device was
    /// actually created, so a Gpu request that fell back to software is visible rather than silent.
    /// </summary>
    public static RenderMode ToRenderMode(RenderingPreference preference) => preference switch
    {
        RenderingPreference.Cpu => RenderMode.SoftwareOnly,
        _ => RenderMode.Default,
    };

    /// <summary>
    /// Apply the process-wide render mode. WPF re-creates its render target, so already-open
    /// windows pick the change up on their next frame.
    /// </summary>
    public static void Apply(RenderingPreference preference)
    {
        RenderOptions.ProcessRenderMode = ToRenderMode(preference);
    }

    public static string Describe(RenderingPreference preference) => preference switch
    {
        RenderingPreference.Gpu => "GPU (Direct3D)",
        RenderingPreference.Cpu => "CPU (software rasteriser)",
        _ => "Automatic (GPU with CPU fallback)",
    };

    /// <summary>Enumerate installed display adapters from the class store (no extra dependencies).</summary>
    public static IReadOnlyList<GraphicsAdapter> EnumerateAdapters()
    {
        var adapters = new List<GraphicsAdapter>();
        const string classKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

        foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using RegistryKey? baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using RegistryKey? root = baseKey.OpenSubKey(classKey);
                if (root is null)
                {
                    continue;
                }

                foreach (string subName in root.GetSubKeyNames())
                {
                    if (!subName.StartsWith("0", StringComparison.Ordinal) || subName.Length != 4)
                    {
                        continue;
                    }

                    using RegistryKey? driver = root.OpenSubKey(subName);
                    string? name = driver?.GetValue("DriverDesc") as string;
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        continue;
                    }

                    string version = driver?.GetValue("DriverVersion") as string ?? "unknown";
                    string date = driver?.GetValue("DriverDate") as string ?? "unknown";
                    bool duplicate = adapters.Any(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (!duplicate)
                    {
                        adapters.Add(new GraphicsAdapter(name!, version, date));
                    }
                }
            }
            catch (Exception)
            {
                // Registry access can be restricted; adapter reporting is diagnostics only.
            }
        }

        return adapters;
    }
}
