using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    public bool isHutMovement;
    public float moveSpeed = 5f;
    public Rigidbody2D rb;
    public Animator animator;
    public SceneInfo sceneInfo;

    Vector2 movement;

    void Update()
    {
        /*if (sceneInfo.isPlayerCanMove)
        {
            if (sceneInfo.sceneName == "HilliaHut")
                isHutMovement = true;
            else
                isHutMovement = false;

            animator.SetBool("HutMovement", isHutMovement);

            movement.x = Input.GetAxisRaw("Horizontal");
            animator.SetFloat("Horizontal", movement.x);

            if (isHutMovement)
            {
                movement.y = 0; // �eby ruch g�ra d� by� nie zmienny i r�wny 0
            }
            else
            {
                movement.y = Input.GetAxisRaw("Vertical");
            }

            animator.SetFloat("Vertical", movement.y);
            animator.SetFloat("Speed", movement.sqrMagnitude);
        }
        else
            animator.SetFloat("Speed", 0);*/
    }

    private void FixedUpdate()
    {
        /*if (sceneInfo.isPlayerCanMove)
        {
            rb.MovePosition(rb.position + movement * moveSpeed * Time.fixedDeltaTime);
        }*/
    }
}