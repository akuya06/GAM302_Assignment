using Fusion;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(NetworkObject))]
public class NetworkSkillCaster : NetworkBehaviour
{
    private enum SkillArchetype
    {
        Flame,
        Lightning,
        Heal,
        Tornado,
        CustomDamage
    }

    [System.Serializable]
    private class SkillDefinition
    {
        public int skillId = 1;
        public string skillName = "Skill";
        public SkillArchetype archetype = SkillArchetype.CustomDamage;
        public float cooldownSeconds = 6f;
        public int skillDamage = 35;
        public int healAmount = 30;
        public float skillRange = 40f;
        public float skillRadius = 2.5f;
        public GameObject skillEffectPrefab;
        public float skillEffectLifetime = 2.5f;
    }

    [Header("Skill")]
    [SerializeField] private KeyCode castKey = KeyCode.F;
    [SerializeField] private SkillDefinition[] skills;

    [Header("Fallback Skill (Used if SkillId not found)")]
    [SerializeField] private int fallbackSkillId = 1;
    [SerializeField] private float fallbackCooldownSeconds = 6f;
    [SerializeField] private int fallbackSkillDamage = 35;
    [SerializeField] private float fallbackSkillRange = 40f;
    [SerializeField] private float fallbackSkillRadius = 2.5f;
    [SerializeField] private GameObject fallbackSkillEffectPrefab;
    [SerializeField] private float fallbackSkillEffectLifetime = 2.5f;

    [Header("Common")]
    [SerializeField] private LayerMask skillHitMask = ~0;
    [SerializeField] private float flameForwardOffset = 1.2f;
    [SerializeField] private float lightningSpawnHeight = 12f;

    [Header("References")]
    [SerializeField] private Camera aimingCamera;
    [SerializeField] private Transform castPoint;
    [SerializeField] private Text cooldownText;
    [SerializeField] private NetworkAudioSync networkAudioSync;
    [SerializeField] private bool allowRuntimeSkillSwapByNumberKeys = true;

    [Networked] private float NextSkillReadyTime { get; set; }

    private bool _queuedCast;
    private NetworkPlayer _networkPlayer;

    public override void Spawned()
    {
        _networkPlayer = GetComponent<NetworkPlayer>();

        if (networkAudioSync == null)
        {
            networkAudioSync = GetComponent<NetworkAudioSync>();
        }

        if (aimingCamera == null)
        {
            aimingCamera = GetComponentInChildren<Camera>(true);
        }
    }

    private void Update()
    {
        if (Object == null || !Object.HasInputAuthority)
        {
            return;
        }

        HandleRuntimeSkillSwapHotkeys();

        if (Input.GetKeyDown(castKey))
        {
            _queuedCast = true;
        }

        UpdateCooldownText();
    }

    public override void FixedUpdateNetwork()
    {
        if (!Object.HasInputAuthority)
        {
            return;
        }

        if (!_queuedCast)
        {
            return;
        }

        _queuedCast = false;
        TryCastSkill();
    }

    private void TryCastSkill()
    {
        if (Runner == null || !Runner.IsRunning)
        {
            return;
        }

        SkillDefinition currentSkill = ResolveSkill(GetCurrentSkillId());

        float now = (float)Runner.SimulationTime;
        if (now < NextSkillReadyTime)
        {
            return;
        }

        Vector3 origin = castPoint != null ? castPoint.position : transform.position + Vector3.up;
        Vector3 direction = transform.forward;
        Vector3 targetPosition = origin + direction * currentSkill.skillRange;
        Camera cam = aimingCamera != null ? aimingCamera : Camera.main;

        if (currentSkill.archetype == SkillArchetype.Heal)
        {
            targetPosition = transform.position;
            direction = transform.forward;
        }
        else if (currentSkill.archetype == SkillArchetype.Flame)
        {
            // Flame should be emitted from right in front of the player.
            targetPosition = origin + transform.forward * flameForwardOffset;
            direction = transform.forward;
        }
        else if (cam != null)
        {
            Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));
            if (Physics.Raycast(ray, out RaycastHit hit, currentSkill.skillRange, skillHitMask, QueryTriggerInteraction.Ignore))
            {
                targetPosition = hit.point;
            }
            else
            {
                targetPosition = ray.GetPoint(currentSkill.skillRange);
            }

            direction = (targetPosition - origin).normalized;
        }

        NextSkillReadyTime = now + currentSkill.cooldownSeconds;
        RPC_CastSkill(currentSkill.skillId, origin, direction, targetPosition, now);

        if (networkAudioSync != null)
        {
            networkAudioSync.PlayEvent(NetworkAudioSync.AudioEventType.SkillCast, origin);
        }
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
    private void RPC_CastSkill(int rpcSkillId, Vector3 origin, Vector3 direction, Vector3 targetPosition, float castClientTime)
    {
        SkillDefinition skill = ResolveSkill(rpcSkillId);
        SpawnSkillEffect(skill, origin, direction, targetPosition);

        if (Object.HasStateAuthority)
        {
            ApplySkillOnAuthority(skill, origin, direction, targetPosition);
        }
    }

    private void SpawnSkillEffect(SkillDefinition skill, Vector3 origin, Vector3 direction, Vector3 targetPosition)
    {
        if (skill == null || skill.skillEffectPrefab == null)
        {
            return;
        }

        Vector3 spawnPosition = targetPosition;
        Quaternion lookRotation = direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;

        if (skill.archetype == SkillArchetype.Flame)
        {
            spawnPosition = origin + direction.normalized * flameForwardOffset;
        }
        else if (skill.archetype == SkillArchetype.Lightning)
        {
            spawnPosition = targetPosition + Vector3.up * lightningSpawnHeight;
            lookRotation = Quaternion.LookRotation(Vector3.down);
        }

        GameObject fx = Instantiate(skill.skillEffectPrefab, spawnPosition, lookRotation);
        Destroy(fx, skill.skillEffectLifetime);
    }

    private void ApplySkillOnAuthority(SkillDefinition skill, Vector3 origin, Vector3 direction, Vector3 targetPosition)
    {
        switch (skill.archetype)
        {
            case SkillArchetype.Heal:
                if (_networkPlayer != null)
                {
                    _networkPlayer.ApplyHealFromAuthority(skill.healAmount);
                }
                break;
            case SkillArchetype.Lightning:
                ApplyLightningDamage(skill, targetPosition);
                break;
            case SkillArchetype.Tornado:
                ApplyTornadoDamage(skill, targetPosition);
                break;
            case SkillArchetype.Flame:
            case SkillArchetype.CustomDamage:
            default:
                ApplySkillDamage(skill, targetPosition);
                break;
        }
    }

    private void ApplySkillDamage(SkillDefinition skill, Vector3 targetPosition)
    {
        Collider[] hits = Physics.OverlapSphere(targetPosition, skill.skillRadius, skillHitMask, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider hit = hits[i];
            if (hit == null)
            {
                continue;
            }

            Zombie zombie = hit.GetComponentInParent<Zombie>();
            if (zombie != null && !zombie.isDead)
            {
                zombie.TakeDamage(skill.skillDamage);
                continue;
            }

            NetworkPlayer targetPlayer = hit.GetComponentInParent<NetworkPlayer>();
            if (targetPlayer == null)
            {
                continue;
            }

            if (_networkPlayer != null && targetPlayer == _networkPlayer)
            {
                continue;
            }

            targetPlayer.RequestDamage(skill.skillDamage, Object.InputAuthority);
        }
    }

    private void ApplyLightningDamage(SkillDefinition skill, Vector3 targetPosition)
    {
        Collider[] hits = Physics.OverlapSphere(targetPosition, skill.skillRadius, skillHitMask, QueryTriggerInteraction.Collide);
        Collider best = null;
        float bestDist = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            if (c == null)
            {
                continue;
            }

            float dist = (c.transform.position - targetPosition).sqrMagnitude;
            if (dist < bestDist)
            {
                best = c;
                bestDist = dist;
            }
        }

        if (best == null)
        {
            return;
        }

        int damage = Mathf.RoundToInt(skill.skillDamage * 1.25f);
        Zombie zombie = best.GetComponentInParent<Zombie>();
        if (zombie != null && !zombie.isDead)
        {
            zombie.TakeDamage(damage);
            return;
        }

        NetworkPlayer targetPlayer = best.GetComponentInParent<NetworkPlayer>();
        if (targetPlayer == null || (_networkPlayer != null && targetPlayer == _networkPlayer))
        {
            return;
        }

        targetPlayer.RequestDamage(damage, Object.InputAuthority);
    }

    private void ApplyTornadoDamage(SkillDefinition skill, Vector3 targetPosition)
    {
        Collider[] hits = Physics.OverlapSphere(targetPosition, skill.skillRadius, skillHitMask, QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider hit = hits[i];
            if (hit == null)
            {
                continue;
            }

            Rigidbody rb = hit.attachedRigidbody;
            if (rb != null)
            {
                Vector3 liftDir = Vector3.up * 0.9f + (hit.transform.position - targetPosition).normalized * 0.4f;
                rb.AddForce(liftDir * 9f, ForceMode.Impulse);
            }
        }

        ApplySkillDamage(skill, targetPosition);
    }

    private void UpdateCooldownText()
    {
        if (cooldownText == null || Runner == null || !Runner.IsRunning)
        {
            return;
        }

        float remaining = Mathf.Max(0f, NextSkillReadyTime - (float)Runner.SimulationTime);
        SkillDefinition skill = ResolveSkill(GetCurrentSkillId());
        string namePart = string.IsNullOrWhiteSpace(skill.skillName) ? $"Skill {skill.skillId}" : skill.skillName;
        cooldownText.text = remaining > 0.01f ? $"{namePart} CD: {remaining:0.0}s" : $"{namePart} Ready";
    }

    private int GetCurrentSkillId()
    {
        if (_networkPlayer != null && _networkPlayer.SkillId > 0)
        {
            return _networkPlayer.SkillId;
        }

        return Mathf.Max(1, fallbackSkillId);
    }

    private SkillDefinition ResolveSkill(int requestedSkillId)
    {
        if (skills != null)
        {
            for (int i = 0; i < skills.Length; i++)
            {
                SkillDefinition skill = skills[i];
                if (skill != null && skill.skillId == requestedSkillId)
                {
                    return skill;
                }
            }
        }

        return CreateDefaultSkill(requestedSkillId);
    }

    private void HandleRuntimeSkillSwapHotkeys()
    {
        if (!allowRuntimeSkillSwapByNumberKeys || _networkPlayer == null)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            SwitchSkillLocal(PlayerSkillIds.Flame);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            SwitchSkillLocal(PlayerSkillIds.Lightning);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha3))
        {
            SwitchSkillLocal(PlayerSkillIds.Heal);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha4))
        {
            SwitchSkillLocal(PlayerSkillIds.Tornado);
        }
    }

    private void SwitchSkillLocal(int skillId)
    {
        if (!_networkPlayer.TrySetSkillIdLocal(skillId))
        {
            return;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetSelectedSkillId(skillId);
        }
    }

    private SkillDefinition CreateDefaultSkill(int requestedSkillId)
    {
        switch (requestedSkillId)
        {
            case PlayerSkillIds.Flame:
                return new SkillDefinition
                {
                    skillId = PlayerSkillIds.Flame,
                    skillName = "Phun Lua",
                    archetype = SkillArchetype.Flame,
                    cooldownSeconds = 4f,
                    skillDamage = 24,
                    skillRange = 16f,
                    skillRadius = 3f,
                    skillEffectPrefab = fallbackSkillEffectPrefab,
                    skillEffectLifetime = fallbackSkillEffectLifetime,
                };
            case PlayerSkillIds.Lightning:
                return new SkillDefinition
                {
                    skillId = PlayerSkillIds.Lightning,
                    skillName = "Giat Set",
                    archetype = SkillArchetype.Lightning,
                    cooldownSeconds = 6f,
                    skillDamage = 42,
                    skillRange = 28f,
                    skillRadius = 1.5f,
                    skillEffectPrefab = fallbackSkillEffectPrefab,
                    skillEffectLifetime = fallbackSkillEffectLifetime,
                };
            case PlayerSkillIds.Heal:
                return new SkillDefinition
                {
                    skillId = PlayerSkillIds.Heal,
                    skillName = "Hoi Mau",
                    archetype = SkillArchetype.Heal,
                    cooldownSeconds = 10f,
                    skillDamage = 0,
                    healAmount = 35,
                    skillRange = 1f,
                    skillRadius = 1f,
                    skillEffectPrefab = fallbackSkillEffectPrefab,
                    skillEffectLifetime = fallbackSkillEffectLifetime,
                };
            case PlayerSkillIds.Tornado:
                return new SkillDefinition
                {
                    skillId = PlayerSkillIds.Tornado,
                    skillName = "Loc Xoay",
                    archetype = SkillArchetype.Tornado,
                    cooldownSeconds = 8f,
                    skillDamage = 30,
                    skillRange = 20f,
                    skillRadius = 4f,
                    skillEffectPrefab = fallbackSkillEffectPrefab,
                    skillEffectLifetime = fallbackSkillEffectLifetime,
                };
            default:
                return new SkillDefinition
                {
                    skillId = Mathf.Max(1, requestedSkillId),
                    skillName = "Fallback",
                    archetype = SkillArchetype.CustomDamage,
                    cooldownSeconds = fallbackCooldownSeconds,
                    skillDamage = fallbackSkillDamage,
                    skillRange = fallbackSkillRange,
                    skillRadius = fallbackSkillRadius,
                    skillEffectPrefab = fallbackSkillEffectPrefab,
                    skillEffectLifetime = fallbackSkillEffectLifetime,
                };
        }
    }
}
