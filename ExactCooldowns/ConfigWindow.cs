using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace ExactCooldowns;

public sealed class ConfigWindow : Window
{
    private readonly Configuration config;

    public ConfigWindow(Configuration config)
        : base("Exact Cooldowns - Settings###ExactCooldownsConfig")
    {
        this.config = config;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(360, 150),
            MaximumSize = new Vector2(500, 240),
        };
    }

    public override void Draw()
    {
        var changed = false;

        var twoDecimals = config.TwoDecimalPlaces;
        if (ImGui.Checkbox("Two decimal places (XX.XX)", ref twoDecimals))
        {
            config.TwoDecimalPlaces = twoDecimals;
            changed = true;
        }

        var useThreshold = config.UseDecimalThreshold;
        if (ImGui.Checkbox("Show decimals only below threshold", ref useThreshold))
        {
            config.UseDecimalThreshold = useThreshold;
            changed = true;
        }

        if (config.UseDecimalThreshold)
        {
            var threshold = config.DecimalThresholdSeconds;
            ImGui.SetNextItemWidth(180f);
            if (ImGui.SliderFloat("Threshold (seconds)", ref threshold, 1.0f, 300.0f, "%.0f s"))
            {
                config.DecimalThresholdSeconds = threshold;
                changed = true;
            }
        }

        if (changed)
            config.Save();
    }
}