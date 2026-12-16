/* Copyright (c) 2017 Rick (rick 'at' gibbed 'dot' us)
 * 
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 * 
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 * 
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 * 
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 * 
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

// MODIFIED BUILD: new file, not part of Rick Gibbed's original source.

using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Gibbed.Frostbite3.Unbundling
{
    /// <summary>
    /// Keeps tools from writing into the game folder. Call before reading any game data.
    /// </summary>
    public static class OutputPathGuard
    {
        /// <summary>
        /// Returns the full output path, or null and an error if the path isn't safe to write to.
        /// </summary>
        public static string Check(string gamePath, string outputPath, out string error)
        {
            if (string.IsNullOrWhiteSpace(gamePath) == true || string.IsNullOrWhiteSpace(outputPath) == true)
            {
                error = "a game folder and an output file are both required";
                return null;
            }

            try
            {
                var fullGamePath = Path.GetFullPath(gamePath);
                var fullOutputPath = Path.GetFullPath(outputPath);

                if (Directory.Exists(fullGamePath) == false)
                {
                    error = string.Format("game folder '{0}' doesn't exist", fullGamePath);
                    return null;
                }

                // Checked as typed, and again with links, short names and mapped drives resolved.
                if (IsSameOrInside(fullGamePath, fullOutputPath) == true)
                {
                    error = string.Format("output file '{0}' is inside the game folder", fullOutputPath);
                    return null;
                }

                if (Directory.Exists(fullOutputPath) == true)
                {
                    error = string.Format("output '{0}' is a folder, but must be a file", fullOutputPath);
                    return null;
                }

                var outputParentPath = Path.GetDirectoryName(fullOutputPath);
                if (Directory.Exists(outputParentPath) == false)
                {
                    error = string.Format("output folder '{0}' doesn't exist", outputParentPath);
                    return null;
                }

                var realGamePath = GetRealPath(fullGamePath);
                var realOutputPath = File.Exists(fullOutputPath) == true
                                         ? GetRealPath(fullOutputPath)
                                         : Path.Combine(GetRealPath(outputParentPath), Path.GetFileName(fullOutputPath));
                if (realOutputPath.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase) == true)
                {
                    // A network path can lead back to this PC, and that can't be recognized reliably.
                    error = string.Format("output file '{0}' is on a network path; use a local folder", fullOutputPath);
                    return null;
                }

                if (IsSameOrInside(realGamePath, realOutputPath) == true)
                {
                    error = string.Format("output file '{0}' leads into the game folder ('{1}')",
                                          fullOutputPath,
                                          realOutputPath);
                    return null;
                }

                error = null;
                return fullOutputPath;
            }
            catch (Exception e)
            {
                // If the path can't be checked, it isn't safe.
                error = "could not check the output path: " + e.Message;
                return null;
            }
        }

        private static bool IsSameOrInside(string folderPath, string path)
        {
            var folder = AddSeparator(folderPath);
            return AddSeparator(path).StartsWith(folder, StringComparison.OrdinalIgnoreCase);
        }

        private static string AddSeparator(string path)
        {
            return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }

        private static string GetRealPath(string path)
        {
            // Access 0 only asks for information; the file or folder isn't opened for reading or writing.
            using (var handle = CreateFile(path,
                                           0,
                                           FileShare.ReadWrite | FileShare.Delete,
                                           IntPtr.Zero,
                                           FileMode.Open,
                                           _BackupSemantics,
                                           IntPtr.Zero))
            {
                if (handle.IsInvalid == true)
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }

                var buffer = new StringBuilder(32768);
                var length = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
                if (length == 0 || length >= buffer.Capacity)
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }
                return buffer.ToString();
            }
        }

        private const uint _BackupSemantics = 0x02000000; // needed to open folders

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string fileName,
                                                        uint desiredAccess,
                                                        FileShare shareMode,
                                                        IntPtr securityAttributes,
                                                        FileMode creationDisposition,
                                                        uint flagsAndAttributes,
                                                        IntPtr templateFile);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle file,
                                                            StringBuilder filePath,
                                                            uint filePathLength,
                                                            uint flags);
    }
}
