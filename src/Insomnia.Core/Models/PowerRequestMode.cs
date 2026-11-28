namespace Insomnia.Core.Models;

/// <summary>What the active power request keeps awake.</summary>
public enum PowerRequestMode
{
    /// <summary>Prevents automatic system sleep; the monitor may still turn off.</summary>
    SystemOnly,

    /// <summary>Prevents automatic system sleep and monitor timeout.</summary>
    SystemAndDisplay,
}
