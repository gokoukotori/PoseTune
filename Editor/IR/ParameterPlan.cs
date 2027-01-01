using System.Collections.Generic;
using System.Linq;
using Gokoukotori.PoseTune;

namespace Gokoukotori.PoseTune.Editor
{
    public sealed class ParameterPlan
    {
        public List<ParameterDefinition> Parameters = new();
        public List<string> DuplicateParameterNames = new();
        public PoseSelectionPlan PoseSelection = new();

        public int SyncedCost => Parameters.Sum(p => p.SyncedCost);

        public ParameterDefinition Find(string name)
        {
            return Parameters.FirstOrDefault(p => p.Name == name);
        }
    }

    public sealed class ParameterDefinition
    {
        public string Name = "";
        public PoseTuneParameterValueType ValueType = PoseTuneParameterValueType.Float;
        public PoseTuneParameterSyncType SyncType;
        public bool Saved;
        public bool LocalOnly;
        public bool AnimatorOnly;

        // Only PoseTune's selection, mode and height controls override MA's numeric settings.
        internal int? UnsignedBitWidth;
        public int BitWidth => ValueType == PoseTuneParameterValueType.Bool ? 1 : UnsignedBitWidth ?? 8;
        public bool IsUnsigned => ValueType == PoseTuneParameterValueType.Int || UnsignedBitWidth.HasValue;
        public bool NetworkSynced => !AnimatorOnly && !LocalOnly && SyncType != PoseTuneParameterSyncType.NotSynced;
        public int SyncedCost => NetworkSynced ? BitWidth : 0;

        /// <summary>
        /// The name refers to a parameter the avatar owns (read by a pose's own motion). It is added to the
        /// PoseTune controller but not declared to Modular Avatar, so it is neither auto-renamed nor added to
        /// Expression Parameters.
        /// </summary>
        public bool SharedWithAvatar;

        public float DefaultValue;
    }

    public enum PoseTuneParameterValueType
    {
        Bool,
        Int,
        Float
    }
}
