using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Opsional: menggerakkan Animator hewan buatan sendiri dari fase Intruder.
    /// Parameter yang tidak ada di Animator Controller dilewati (tidak error).
    /// Bool: Moving, Attacking, Fleeing.
    [RequireComponent(typeof(Intruder))]
    public class IntruderAnimatorDriver : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] string movingBool = "Moving", attackingBool = "Attacking", fleeingBool = "Fleeing";

        Intruder intruder;
        readonly HashSet<int> has = new HashSet<int>();
        int hMoving, hAttacking, hFleeing;

        void Awake()
        {
            intruder = GetComponent<Intruder>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            hMoving = Animator.StringToHash(movingBool);
            hAttacking = Animator.StringToHash(attackingBool);
            hFleeing = Animator.StringToHash(fleeingBool);
            if (animator && animator.runtimeAnimatorController)
                foreach (var p in animator.parameters) has.Add(p.nameHash);
        }

        void Update()
        {
            if (!animator) return;
            var ph = intruder.Phase;
            Set(hMoving, ph == IntruderPhase.Approach || ph == IntruderPhase.Flee);
            Set(hAttacking, ph == IntruderPhase.Attack);
            Set(hFleeing, ph == IntruderPhase.Flee);
        }

        void Set(int hash, bool v) { if (has.Contains(hash)) animator.SetBool(hash, v); }
    }
}
