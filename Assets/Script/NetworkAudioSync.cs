using System.Collections.Generic;
using Fusion;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class NetworkAudioSync : NetworkBehaviour
{
    public enum AudioEventType
    {
        GunShot = 0,
        SkillCast = 1,
        ZombieHit = 2
    }

    [Header("Audio Clips")]
    [SerializeField] private AudioClip gunShotClip;
    [SerializeField] private AudioClip skillCastClip;
    [SerializeField] private AudioClip zombieHitClip;

    [Header("Settings")]
    [SerializeField, Range(0f, 1f)] private float playbackVolume = 1f;
    [SerializeField] private int dedupeWindowSize = 128;

    private readonly HashSet<ulong> _playedKeys = new HashSet<ulong>();
    private readonly Queue<ulong> _playedOrder = new Queue<ulong>();
    private int _localSequence;

    public void PlayEvent(AudioEventType eventType, Vector3 worldPosition)
    {
        if (Runner == null || !Runner.IsRunning)
        {
            PlayEventLocalOnly(eventType, worldPosition);
            return;
        }

        if (!Object.HasInputAuthority)
        {
            return;
        }

        _localSequence++;
        RPC_PlayEvent((int)eventType, worldPosition, _localSequence, Runner.LocalPlayer);
    }

    public void PlayEventLocalOnly(AudioEventType eventType, Vector3 worldPosition)
    {
        AudioClip clip = ResolveClip(eventType);
        if (clip == null)
        {
            return;
        }

        float sfxVolume = SoundManager.Instance != null ? SoundManager.Instance.sfxVolume : 1f;
        AudioSource.PlayClipAtPoint(clip, worldPosition, playbackVolume * sfxVolume);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
    private void RPC_PlayEvent(int eventTypeValue, Vector3 worldPosition, int sequence, PlayerRef sender)
    {
        ulong eventKey = BuildEventKey(sender, eventTypeValue, sequence);
        if (_playedKeys.Contains(eventKey))
        {
            return;
        }

        _playedKeys.Add(eventKey);
        _playedOrder.Enqueue(eventKey);

        while (_playedOrder.Count > Mathf.Max(8, dedupeWindowSize))
        {
            ulong oldest = _playedOrder.Dequeue();
            _playedKeys.Remove(oldest);
        }

        PlayEventLocalOnly((AudioEventType)eventTypeValue, worldPosition);
    }

    private AudioClip ResolveClip(AudioEventType eventType)
    {
        switch (eventType)
        {
            case AudioEventType.GunShot:
                if (gunShotClip != null)
                {
                    return gunShotClip;
                }

                if (SoundManager.Instance != null && SoundManager.Instance.gunShotClips != null && SoundManager.Instance.gunShotClips.Length > 0)
                {
                    int randomIndex = Random.Range(0, SoundManager.Instance.gunShotClips.Length);
                    return SoundManager.Instance.gunShotClips[randomIndex];
                }
                break;
            case AudioEventType.SkillCast:
                return skillCastClip;
            case AudioEventType.ZombieHit:
                return zombieHitClip;
        }

        return null;
    }

    private static ulong BuildEventKey(PlayerRef sender, int eventTypeValue, int sequence)
    {
        unchecked
        {
            uint player = (uint)Mathf.Max(0, sender.PlayerId);
            uint seq = (uint)Mathf.Max(0, sequence);
            uint evt = (uint)Mathf.Max(0, eventTypeValue);
            return ((ulong)player << 32) ^ ((ulong)seq << 8) ^ evt;
        }
    }
}
