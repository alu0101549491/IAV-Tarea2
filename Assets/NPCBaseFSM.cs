using UnityEngine;
using UnityEngine.AI;

public class NPCBaseFSM : StateMachineBehaviour
{
    protected GameObject NPC;
    protected AIController ai;
    protected Transform opponent;
    protected NavMeshAgent agent;

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        NPC = animator.gameObject;
        ai = NPC.GetComponent<AIController>();
        if (ai != null)
        {
            opponent = ai.GetPlayer();
        }
        agent = NPC.GetComponent<NavMeshAgent>();
    }
}
