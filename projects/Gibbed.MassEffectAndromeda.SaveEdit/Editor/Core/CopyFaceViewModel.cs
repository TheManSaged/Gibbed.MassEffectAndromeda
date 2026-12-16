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

using System.Collections.Generic;
using Caliburn.Micro;
using Gibbed.MassEffectAndromeda.SaveEdit.Editing;
using Gibbed.MassEffectAndromeda.SaveFormats;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>Shows the two faces of another save, to pick one. The other save is only read.</summary>
    internal class CopyFaceViewModel : Screen
    {
        private readonly string _FileName;
        private readonly string _Description;
        private readonly List<FaceCard> _Cards;

        public CopyFaceViewModel(SaveFile source, string fileName)
        {
            this._FileName = fileName;
            this._Description = Safety.Describe(source);
            this._Cards = new List<FaceCard>() { new FaceCard(source.Data, 1), new FaceCard(source.Data, 2) };
            this.DisplayName = "Copy a face from another save";
        }

        public string FileName
        {
            get { return this._FileName; }
        }

        public string Description
        {
            get { return this._Description; }
        }

        public List<FaceCard> Cards
        {
            get { return this._Cards; }
        }

        /// <summary>The chosen face, or null.</summary>
        public FaceCard Choice { get; private set; }

        /// <summary>Where it goes in the open save.</summary>
        public uint TargetSlot { get; private set; }

        public void CopyToRyder(FaceCard card)
        {
            this.Choose(card, 1);
        }

        public void CopyToTwin(FaceCard card)
        {
            this.Choose(card, 2);
        }

        private void Choose(FaceCard card, uint targetSlot)
        {
            this.Choice = card;
            this.TargetSlot = targetSlot;
            this.TryClose(true);
        }

        public void Cancel()
        {
            this.TryClose(false);
        }
    }
}
