using UnityEngine;

public class Hide : NPCBaseFSM
{
    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        base.OnStateEnter(animator, stateInfo, layerIndex);
        if (ai != null)
        {
            ai.ResumeMovement();
        }
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (ai != null)
        {
            ai.CleverHide();
            ai.RegenerateHealth();
        }
    }
}
