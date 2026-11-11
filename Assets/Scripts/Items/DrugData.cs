using UnityEngine;

namespace WashYourHands.Items
{
    /// <summary>
    /// One kind of medicine Bauica can carry. Names are fictional
    /// (design/concept-document.md: fictional labels, no real brands).
    /// </summary>
    [CreateAssetMenu(fileName = "Drug", menuName = "Wash Your Hands/Drug")]
    public sealed class DrugData : ScriptableObject
    {
        /// <summary>Localization key of the name shown in prompts, for example "item.kloravin".</summary>
        public string NameKey = "item.unknown";

        /// <summary>Prescription-only (obat keras): kept in the prescription-drug storeroom.</summary>
        public bool IsPrescriptionOnly;

        /// <summary>From the supplier's drawer: never recorded, and selling it stains Bauica's hands.</summary>
        public bool IsContraband;
    }
}
