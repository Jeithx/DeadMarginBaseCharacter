using UnityEngine;

namespace SertKapital.Character
{
    // Karakterin o anki hareket durumu
    public enum MovementState
    {
        Idle,
        Walking,
        Sprinting,
        Crouch,
        Air,
        Rummaging // Envanter karýþtýrma (Ýleride eklenecek)
    }

    // Aðýrlýk verisini saðlayan arayüz (Envanter sistemi buraya baðlanacak)
    public interface IWeightProvider
    {
        float GetTotalWeight(); // kg cinsinden toplam aðýrlýk
    }

    // Karakterin durumunu okuyan arayüz (Audio ve UI burayý dinleyecek)
    public interface IMovementStateReader
    {
        MovementState CurrentState { get; }
        Vector3 Velocity { get; }
        bool IsGrounded { get; }
        float CurrentSpeed { get; }
    }
}