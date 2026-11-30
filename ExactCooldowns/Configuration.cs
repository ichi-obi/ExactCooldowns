using System;
using Dalamud.Configuration;

namespace ExactCooldowns;

[Serializable]
public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool UseDecimalThreshold { get; set; } = false;

    public float DecimalThresholdSeconds { get; set; } = 5.0f;

    public bool TwoDecimalPlaces { get; set; } = false;

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}