using System;
using UnityEngine;

// Oyuncunun canı. Rakip (chaserAI olan araba) çarptıkça can azalır.
// GameSceneInitializer oyuncu arabasına otomatik ekler.
public class PlayerHealth : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;

    [Header("Çarpışma hasarı")]
    [SerializeField] private float damagePerSpeed = 1.2f;      // çarpışma hızının (m/s) her birimi için hasar
    [SerializeField] private float minHitDamage = 5f;
    [SerializeField] private float maxHitDamage = 35f;
    [SerializeField] private float hitCooldown = 0.5f;         // sn; aynı çarpışma birden çok kez sayılmasın
    [SerializeField] private float contactDamagePerSecond = 4f; // rakip yapışıp iterken saniyede

    public float MaxHealth => maxHealth;
    public float Health { get; private set; }
    public bool IsDead => Health <= 0f;

    public event Action<float, float> OnHealthChanged; // (can, maxCan)
    public event Action OnDied;

    private float _lastHitTime = -999f;

    private void Awake()
    {
        Health = maxHealth;
    }

    private static bool IsChaser(Collision c)
    {
        return c.rigidbody != null && c.rigidbody.GetComponent<chaserAI>() != null;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (IsDead || !IsChaser(collision)) return;
        if (Time.time - _lastHitTime < hitCooldown) return;
        _lastHitTime = Time.time;

        float damage = Mathf.Clamp(collision.relativeVelocity.magnitude * damagePerSpeed, minHitDamage, maxHitDamage);
        TakeDamage(damage);
    }

    private void OnCollisionStay(Collision collision)
    {
        if (IsDead || !IsChaser(collision)) return;
        TakeDamage(contactDamagePerSecond * Time.fixedDeltaTime);
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;
        Health = Mathf.Max(0f, Health - amount);
        OnHealthChanged?.Invoke(Health, maxHealth);
        if (IsDead) OnDied?.Invoke();
    }
}
