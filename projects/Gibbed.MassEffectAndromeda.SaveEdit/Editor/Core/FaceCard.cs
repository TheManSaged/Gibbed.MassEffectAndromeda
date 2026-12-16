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

using System.Linq;
using Gibbed.MassEffectAndromeda.SaveEdit.Editing;
using Gibbed.MassEffectAndromeda.SaveFormats;
using Gibbed.MassEffectAndromeda.SaveFormats.CustomizedParameters;
using CustomizationAgent = Gibbed.MassEffectAndromeda.SaveFormats.ComponentContainerAgents.CustomizationAgent;

namespace Gibbed.MassEffectAndromeda.SaveEdit.Core
{
    /// <summary>One customization slot of a save, as a card.</summary>
    internal class FaceCard
    {
        private readonly uint _Slot;
        private readonly CustomizationAgent.ComponentContainer _Container;
        private readonly CustomizedHeadMorphParameter _Head;
        private readonly CustomizedHairParameter _Hair;

        public FaceCard(SaveData saveData, uint slot)
        {
            this._Slot = slot;
            this._Container = CustomizationFile.GetSlot(saveData, slot);
            if (this._Container != null)
            {
                this._Head = this._Container.Components.OfType<CustomizedHeadMorphParameter>().FirstOrDefault();
                this._Hair = this._Container.Components.OfType<CustomizedHairParameter>().FirstOrDefault();
            }
        }

        public uint Slot
        {
            get { return this._Slot; }
        }

        public CustomizationAgent.ComponentContainer Container
        {
            get { return this._Container; }
        }

        public bool HasData
        {
            get { return this._Container != null; }
        }

        /// <summary>
        /// Slot 1 is the Ryder that is played: it changes during a playthrough, slot 2 never did. Worked out from
        /// saves that all have a male Ryder.
        /// </summary>
        public static string GetName(uint slot)
        {
            return slot == 1 ? "Ryder" : "Twin";
        }

        public string Title
        {
            get { return GetName(this._Slot); }
        }

        public string PartsText
        {
            get
            {
                return this._Container == null
                           ? "Not in this save"
                           : string.Format("{0} parts", this._Container.Components.Count);
            }
        }

        public string HairText
        {
            get
            {
                return this._Hair == null
                           ? "Hairstyle: default"
                           : string.Format("Hairstyle: {0}", this._Hair.HairstyleIndex);
            }
        }

        public string HeadText
        {
            get
            {
                return this._Head == null
                           ? "Head: not stored (game default)"
                           : string.Format("Head: {0} of {1} sliders moved",
                                           this._Head.SliderValues.Count(s => s.Value != 0.0f),
                                           this._Head.SliderValues.Count);
            }
        }

        public RiskInfo ImportRisk
        {
            get { return RiskInfo.Customization; }
        }

        /// <summary>
        /// True if a face is made for the other head model. Brother and sister have different head bases and
        /// different sliders. If one face has no stored head, the flag that differs between the slots has to do.
        /// </summary>
        public static bool IsOtherHead(CustomizationAgent.ComponentContainer source,
                                       CustomizationAgent.ComponentContainer target)
        {
            var sourceHead = source.Components.OfType<CustomizedHeadMorphParameter>().FirstOrDefault();
            var targetHead = target.Components.OfType<CustomizedHeadMorphParameter>().FirstOrDefault();
            return sourceHead == null || targetHead == null
                       ? source.Unknown1 != target.Unknown1
                       : sourceHead.Unknown1 != targetHead.Unknown1 ||
                         sourceHead.SliderValues.Select(s => s.Guid)
                                   .SequenceEqual(targetHead.SliderValues.Select(s => s.Guid)) == false;
        }
    }
}
