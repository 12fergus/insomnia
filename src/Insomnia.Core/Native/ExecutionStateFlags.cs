namespace Insomnia.Core.Native;

/// <summary>EXECUTION_STATE flags from winbase.h.</summary>
[Flags]
public enum ExecutionStateFlags : uint
{
    None = 0,
    ES_SYSTEM_REQUIRED = 0x00000001,
    ES_DISPLAY_REQUIRED = 0x00000002,
    ES_CONTINUOUS = 0x80000000,
}
