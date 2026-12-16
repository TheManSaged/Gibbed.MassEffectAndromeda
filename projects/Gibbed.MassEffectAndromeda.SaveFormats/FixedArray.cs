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

namespace Gibbed.MassEffectAndromeda.SaveFormats
{
    /// <summary>
    /// For arrays that always have the same size in a save. A raw save (.json) couldn't fill them, because they only had
    /// a getter: they stayed empty without any error, and saving wrote zeros.
    /// </summary>
    internal static class FixedArray
    {
        public static void Fill<T>(T[] target, T[] source)
        {
            if (source == null || source.Length != target.Length)
            {
                throw new SaveFormatException(
                    string.Format("expected {0} values, but there are {1}", target.Length, source == null ? 0 : source.Length));
            }
            Array.Copy(source, target, target.Length);
        }
    }
}