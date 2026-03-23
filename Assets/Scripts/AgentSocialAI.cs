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

    [Header("Debug")]
    [SerializeField] private SocialState _state = SocialState.Alone;

    private float _allyTimer;

    public SocialState CurrentState => _state;
    public bool IsAllied => _state == SocialState.Allies || _state == SocialState.Friends;
    public bool IsFriend => _state == SocialState.Friends;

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
            return;
        }

        float distance = Vector3.Distance(transform.position, partner.transform.position);
        if (distance <= allyDistance)
        {
            _allyTimer += Time.deltaTime;
            _state = _allyTimer >= allyConfirmDuration ? SocialState.Allies : SocialState.Approaching;
        }
        else
        {
            _allyTimer = 0f;
            _state = SocialState.Alone;
        }
    }

    public void BecomeFriends()
    {
        _state = SocialState.Friends;
    }

    private AgentSocialAI FindNearestPartner()
    {
        AgentSocialAI[] all = FindObjectsOfType<AgentSocialAI>();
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
