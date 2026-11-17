using System;
using System.IO;

namespace Snowrail.Map.Presentation
{
    /// <summary>Worker-safe access to local chunk files, including long Windows installation paths.</summary>
    internal static class MapStreamFile
    {
        internal static FileStream OpenRead(string path)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            // The streaming controller has already checked the data-root boundary.
            // Prefix only the final IO path; keep serialized relative paths portable.
            if (!path.StartsWith(@"\\?\", StringComparison.Ordinal))
            {
                path = Path.GetFullPath(path);
                if (path.Length >= 248)
                    path = path.StartsWith(@"\\", StringComparison.Ordinal)
                        ? @"\\?\UNC\" + path.Substring(2)
                        : @"\\?\" + path;
            }
#endif
            return File.OpenRead(path);
        }
    }
}
