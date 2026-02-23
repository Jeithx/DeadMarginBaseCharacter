using UnityEngine;

namespace SertKapital.Character
{
    /// <summary>
    /// Gerçek Envanter sistemi yazýlana kadar aðýrlýðý simüle etmek için kullanýlýr.
    /// Inspector'dan slider ile aðýrlýðý deðiþtirip fiziði test edebilirsiniz.
    /// </summary>
    public class DebugWeightProvider : MonoBehaviour, IWeightProvider
    {
        [Header("Test Controls")]
        [Range(0, 100)]
        [Tooltip("Test için toplam aðýrlýk (kg)")]
        public float debugTotalWeight = 0.0f;

        public float GetTotalWeight()
        {
            return debugTotalWeight;
        }
    }
}