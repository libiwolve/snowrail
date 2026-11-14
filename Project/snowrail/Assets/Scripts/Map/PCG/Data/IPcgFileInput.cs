using System.Collections.Generic;

namespace Snowrail.Map.PCG
{
    /// <summary>External files consumed by a data source, including archive members.
    /// Generation tools can identify inputs without constructing the whole world.</summary>
    public interface IPcgFileInput
    {
        IEnumerable<string> InputFiles { get; }
    }
}
