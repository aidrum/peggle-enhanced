using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework.Graphics;

namespace Sexy
{
    /// <summary>
    /// Development aid: SEXY_TRACE_TEXTURES=file appends, once each, "open path" for every content file read and
    /// "draw path" for every texture drawn (named by the content path it was loaded from), to find which shipped art a
    /// build really uses. Off (no cost) when unset.
    /// </summary>
    public static class TextureTrace
    {
        private static readonly string sPath = Environment.GetEnvironmentVariable("SEXY_TRACE_TEXTURES");

        private static readonly HashSet<string> sSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static void Drawn(Texture2D theTexture)
        {
            if (sPath != null && theTexture != null && !string.IsNullOrEmpty(theTexture.Name))
            {
                Write("draw " + theTexture.Name);
            }
        }

        /// <summary>A content file was opened (ContentFS), by its path under the content root.</summary>
        public static void Opened(string thePath)
        {
            if (sPath != null)
            {
                Write("open " + thePath);
            }
        }

        private static void Write(string theLine)
        {
            lock (sSeen)
            {
                if (sSeen.Add(theLine))
                {
                    try
                    {
                        File.AppendAllText(sPath, theLine + "\n");
                    }
                    catch (IOException)
                    {
                    }
                }
            }
        }
    }
}
