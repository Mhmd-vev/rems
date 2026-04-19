using UnityEngine;

public class AgentSocialAI : MonoBehaviour
{
    public enum SocialState
    {
        Alone,
        Approaching,
        Allies,
        Friends
    }

    [Header("Social")]
    public AgentSocialAI partner;
    public bool autoFindPartner = true;
    public float allyDistance = 8f;
    public float allyConfirmDuration = 2f;
    [Tooltip("Une fois allies, ils le restent pour eviter les oscillations de priorite IA.")]
    public bool keepAllianceOnceConfirmed = true;

    [Header("Debug")]
    [SerializeField] private SocialState _state = SocialState.Alone;
    [SerializeField] private bool _allianceLocked;

    private float _allyTimer;

    public SocialState CurrentState => _state;
    public bool IsAllied => _state == SocialState.Allies || _state == SocialState.Friends;
    public bool IsFriend => _state == SocialState.Friends;

    private void Awake()
    {
        if (partner != null)
        {
            autoFindPartner = false;
        }
    }

    private void Update()
    {
        if (_state == SocialState.Friends) return;

        if (partner == null && autoFindPartner)
        {
            partner = FindNearestPartner();
        }

        if (partner == null)
        {
            _allyTimer = 0f;
            _state = SocialState.Alone;
            _allianceLocked = false;
            return;
        }

        if (keepAllianceOnceConfirmed && _allianceLocked)
        {
            _state = SocialState.Allies;
            return;
        }

        float distance = Vector3.Distance(transform.position, partner.transform.position);
        if (distance <= allyDistance)
        {
            _allyTimer += Time.deltaTime;
            if (_allyTimer >= allyConfirmDuration)
            {
                _state = SocialState.Allies;
                if (keepAllianceOnceConfirmed) _allianceLocked = true;
            }
            else
            {
                _state = SocialState.Approaching;
            }
        }
        else
        {
            if (!keepAllianceOnceConfirmed || !_allianceLocked)
            {
                _allyTimer = 0f;
                _state = SocialState.Alone;
            }
            else
            {
                _state = SocialState.Allies;
            }
        }
    }

    public void BecomeFriends()
    {
        _state = SocialState.Friends;
        _allianceLocked = true;
    }

    private AgentSocialAI FindNearestPartner()
    {
        AgentSocialAI[] all = FindObjectsByType<AgentSocialAI>(FindObjectsSortMode.None);
        AgentSocialAI nearest = null;
        float best = float.MaxValue;

        for (int i = 0; i < all.Length; i++)
        {
            AgentSocialAI candidate = all[i];
            if (candidate == null || candidate == this) continue;

            float d = Vector3.Distance(transform.position, candidate.transform.position);
            if (d < best)
            {
                best = d;
                nearest = candidate;
            }
        }

        return nearest;
    }
}
