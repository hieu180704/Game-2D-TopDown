using System.Collections;
using UnityEngine;

public class Player : MonoBehaviour
{
    [SerializeField] private PlayerStatsSO baseStats;

    [Header("SFX")]
    [SerializeField] private AudioClip[] footstepClip;
    [SerializeField] private AudioClip[] dashClip;
    [SerializeField] private AudioClip[] takeDamageClip;

    [Header("Movement")]
    private float moveSpeed;

    [Header("Health")]
    private float maxHealth;
    private float currentHealth;

    [Header("Damage")]
    [SerializeField] private float baseDamage;
    private float damageMultiplier = 1f;
    public float DamageMultiplier => damageMultiplier;
    public float BaseDamage => baseDamage;

    [Header("Dash")]
    [SerializeField] private float dashSpeedMultiplier = 2f;
    [SerializeField] private float dashDuration = 0.4f;
    private float dashCooldown;
    private float dashTime = 0f;
    private float dashCooldownTime = 0f;
    private bool isDashing = false;

    private Rigidbody2D rb;
    private Animator animator;
    private GameUI gameUI;
    private float footstepDelay = 0.3f;
    private float dashFootstepDelay = 0.15f;
    private float lastFootstepTime;

    // Buff states
    private bool hasInfiniteAmmo = false;
    public bool HasInfiniteAmmo => hasInfiniteAmmo;

    private bool isInvincible = false;
    public bool IsInvincible => isInvincible;

    // Buff coroutines & end times
    private Coroutine damageBuffRoutine;
    private float damageBuffEndTime;

    private Coroutine infiniteAmmoRoutine;
    private float infiniteAmmoEndTime;

    private Coroutine invincibleRoutine;
    private float invincibleEndTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        gameUI = FindFirstObjectByType<GameUI>();
    }

    void Start()
    {
        if (baseStats.gems == 0)
            baseStats.LoadStats();

        baseDamage = baseStats.GetBaseDamage();
        moveSpeed = baseStats.GetMoveSpeed();
        dashCooldown = baseStats.dashCooldown;
        maxHealth = baseStats.GetMaxHealth();
        currentHealth = maxHealth;

        gameUI.UpdateHpBar(currentHealth, maxHealth);
        gameUI.UpdateDashBar(1f);
        gameUI.UpdateGemText();
    }

    void Update()
    {
        HandleMovement();
        HandleAnimations();

        if (dashCooldownTime > 0)
        {
            dashCooldownTime -= Time.deltaTime;
            dashCooldownTime = Mathf.Max(dashCooldownTime, 0f);
            gameUI.UpdateDashBar(1f - (dashCooldownTime / dashCooldown), dashCooldownTime);
        }
    }

    void HandleMovement()
    {
        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        float speed = isDashing ? moveSpeed * dashSpeedMultiplier : moveSpeed;
        rb.linearVelocity = input.normalized * speed;

        if (input != Vector2.zero && SoundFXManager.Instance != null && footstepClip != null)
        {
            float currentDelay = isDashing ? dashFootstepDelay : footstepDelay;
            if (Time.time >= lastFootstepTime + currentDelay)
            {
                SoundFXManager.Instance.PlayRandomSoundFXClip(footstepClip, transform, 0.5f);
                lastFootstepTime = Time.time;
            }
        }

        if ((Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.F)) && !isDashing && dashCooldownTime <= 0)
        {
            isDashing = true;
            dashTime = dashDuration;
            dashCooldownTime = dashCooldown;

            gameUI.UpdateDashBar(0f);

            if (SoundFXManager.Instance != null && dashClip != null)
                SoundFXManager.Instance.PlayRandomSoundFXClip(dashClip, transform, 0.3f);
        }

        if (isDashing)
        {
            dashTime -= Time.deltaTime;
            if (dashTime <= 0f) isDashing = false;
        }

        if (dashCooldownTime > 0f)
            gameUI.UpdateDashBar(1f - dashCooldownTime / dashCooldown, dashCooldownTime);
    }

    void HandleAnimations()
    {
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");
        bool isMoving = Mathf.Abs(horizontal) > 0.1f || Mathf.Abs(vertical) > 0.1f;
        animator.SetBool("isRun", isMoving);

        if (!isMoving)
        {
            animator.Play("PlayerTrueIdle_Down");
            return;
        }

        if (Mathf.Abs(horizontal) > Mathf.Abs(vertical))
        {
            if (horizontal > 0.1f) animator.Play(vertical > 0.1f ? "PlayerIdle_RightUp" : "PlayerIdle_RightDown");
            else animator.Play(vertical > 0.1f ? "PlayerIdle_LeftUp" : "PlayerIdle_LeftDown");
        }
        else
        {
            animator.Play(vertical > 0.1f ? "PlayerIdle_Up" : "PlayerIdle_Down");
        }
    }

    public void TakeDamage(float damage)
    {
        if (isInvincible) return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(currentHealth, 0);
        gameUI.UpdateHpBar(currentHealth, maxHealth);
        SoundFXManager.Instance.PlayRandomSoundFXClip(takeDamageClip, transform, 0.5f);

        if (currentHealth <= 0) Death();
    }

    private void Death()
    {
        rb.linearVelocity = Vector2.zero;
        animator.SetTrigger("Death");
        enabled = false;
        gameUI.OpenGameOverPanel();
    }

    public void OnDeathAnimationEnd() => animator.speed = 0;

    public void ApplyUpgrade(UpgradeSO upgrade)
    {
        if (upgrade == null) return;

        maxHealth += upgrade.extraHealth;
        currentHealth += upgrade.extraHealth;
        gameUI.UpdateHpBar(currentHealth, maxHealth);

        dashCooldown -= upgrade.dashCooldownReduction;
        dashCooldown = Mathf.Max(0.1f, dashCooldown);

        moveSpeed += upgrade.extraSpeed;

        if (upgrade.extraGems > 0)
        {
            baseStats.gems += (int)upgrade.extraGems;
            gameUI.UpdateGemText();
            baseStats.SaveStats();
        }

        if (upgrade.reloadTimeReduction > 0)
        {
            Pistol pistol = FindFirstObjectByType<Pistol>();
            pistol?.ApplyReloadUpgrade(upgrade.reloadTimeReduction);
        }
    }

    public void AddGems(int amount)
    {
        baseStats.gems += amount;
        baseStats.SaveStats();
        gameUI.UpdateGemText();
    }

    public void Heal(float amount)
    {
        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        gameUI.UpdateHpBar(currentHealth, maxHealth);
    }

    public void FullHeal()
    {
        currentHealth = maxHealth;
        gameUI.UpdateHpBar(currentHealth, maxHealth);
    }

    public void AddSpeed(float amount, float duration)
    {
        moveSpeed += amount;
        StartCoroutine(SpeedBuffCoroutine(amount, Time.time + duration));
    }

    private IEnumerator SpeedBuffCoroutine(float amount, float endTime)
    {
        while (Time.time < endTime) yield return null;
        moveSpeed -= amount;
    }

    // ====== Damage Buff ======

    public void AddDamageMultiplier(float multiplier, float duration)
    {
        // Nếu đang có buff, dừng coroutine cũ
        if (damageBuffRoutine != null)
            StopCoroutine(damageBuffRoutine);

        // Bắt đầu coroutine mới
        damageBuffRoutine = StartCoroutine(DamageBuffRoutine(multiplier, duration));
        gameUI.ShowDamageBuff(duration);
    }

    private IEnumerator DamageBuffRoutine(float multiplier, float duration)
    {
        // Luôn set multiplier = multiplier mong muốn (ví dụ 2)
        damageMultiplier = multiplier;

        // Kéo dài buff trong duration
        damageBuffEndTime = Time.time + duration;

        while (Time.time < damageBuffEndTime)
        {
            float remaining = damageBuffEndTime - Time.time;
            gameUI.UpdateDamageBuff(remaining);
            yield return null;
        }

        // Khi kết thúc, reset về 1
        damageMultiplier = 1f;
        damageBuffRoutine = null;
        gameUI.HideDamageBuff();
    }

    // ====== Infinite Ammo ======
    public void AddInfiniteAmmo(float duration)
    {
        hasInfiniteAmmo = true;
        infiniteAmmoEndTime = Mathf.Max(infiniteAmmoEndTime, Time.time + duration);

        if (infiniteAmmoRoutine == null)
            infiniteAmmoRoutine = StartCoroutine(InfiniteAmmoCoroutine());
    }

    private IEnumerator InfiniteAmmoCoroutine()
    {
        gameUI.ShowInfiniteAmmoBuff(infiniteAmmoEndTime - Time.time);

        while (Time.time < infiniteAmmoEndTime)
        {
            gameUI.UpdateInfiniteAmmoBuff(infiniteAmmoEndTime - Time.time);
            yield return null;
        }

        hasInfiniteAmmo = false;
        infiniteAmmoRoutine = null;
        gameUI.HideInfiniteAmmoBuff();
    }

    // ====== Invincibility ======
    public void AddInvincibility(float duration)
    {
        isInvincible = true;
        invincibleEndTime = Mathf.Max(invincibleEndTime, Time.time + duration);

        if (invincibleRoutine == null)
            invincibleRoutine = StartCoroutine(InvincibilityCoroutine());
    }

    private IEnumerator InvincibilityCoroutine()
    {
        gameUI.ShowInvincibilityBuff(invincibleEndTime - Time.time);

        while (Time.time < invincibleEndTime)
        {
            gameUI.UpdateInvincibilityBuff(invincibleEndTime - Time.time);
            yield return null;
        }

        isInvincible = false;
        invincibleRoutine = null;
        gameUI.HideInvincibilityBuff();
    }
}
