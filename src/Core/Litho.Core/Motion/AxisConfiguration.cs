namespace Litho.Core.Motion;

/// <summary>单个轴的配置。</summary>
public class AxisConfiguration
{
    public int Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public AxisRole Role { get; set; } = AxisRole.Unassigned;
}

/// <summary>设备轴配置（轴数与角色可配置，默认 13 轴）。</summary>
public class EquipmentConfiguration
{
    public IReadOnlyList<AxisConfiguration> Axes { get; }

    public int AxisCount => Axes.Count;

    public EquipmentConfiguration(IReadOnlyList<AxisConfiguration> axes) => Axes = axes;

    /// <summary>生成默认配置：按 AxisRole 顺序依次分配角色。</summary>
    public static EquipmentConfiguration CreateDefault(int axisCount = 13)
    {
        var roles = Enum.GetValues<AxisRole>()
                         .Where(r => r != AxisRole.Unassigned)
                         .ToArray();

        var axes = new List<AxisConfiguration>(axisCount);
        for (int i = 0; i < axisCount; i++)
        {
            var role = i < roles.Length ? roles[i] : AxisRole.Unassigned;
            axes.Add(new AxisConfiguration { Index = i, Name = $"Axis{i + 1}", Role = role });
        }

        return new EquipmentConfiguration(axes);
    }
}
