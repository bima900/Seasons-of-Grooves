using System.Collections.Generic;
using UnityEngine;

namespace SeasonsOfGrooves
{
    /// Adaptor siap pakai untuk karakter ber-Animator. Tempel di prefab penanam,
    /// lalu samakan nama parameter dengan Animator Controller-nya (atau ubah namanya di sini).
    ///   Bool    : Moving, Working
    ///   Trigger : Clear, Plant, Water, Shoo
    /// Parameter yang tidak ada di controller dilewati tanpa error.
    public class AnimatorPlanterAvatar : MonoBehaviour, IPlanterAvatar
    {
        [SerializeField] Animator animator;
        [SerializeField] string movingBool = "Moving", workingBool = "Working";
        [SerializeField] string clearTrigger = "Clear", plantTrigger = "Plant",
                                waterTrigger = "Water", shooTrigger = "Shoo";

        readonly HashSet<int> has = new HashSet<int>();

        void Awake()
        {
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (animator && animator.runtimeAnimatorController)
                foreach (var p in animator.parameters) has.Add(p.nameHash);
        }

        public void SetMoving(bool moving) => SetBool(movingBool, moving);

        public void BeginAction(PlanterAction action, float duration)
        {
            SetBool(workingBool, true);
            switch (action)
            {
                case PlanterAction.Clear: Trigger(clearTrigger); break;
                case PlanterAction.Plant: Trigger(plantTrigger); break;
                case PlanterAction.Water: Trigger(waterTrigger); break;
                case PlanterAction.Shoo: Trigger(shooTrigger); break;
            }
        }

        public void EndAction(PlanterAction action) => SetBool(workingBool, false);

        void SetBool(string n, bool v)
        {
            int h = Animator.StringToHash(n);
            if (animator && has.Contains(h)) animator.SetBool(h, v);
        }

        void Trigger(string n)
        {
            int h = Animator.StringToHash(n);
            if (animator && has.Contains(h)) animator.SetTrigger(h);
        }
    }
}
