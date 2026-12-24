using System.Collections.Generic;
using UnityEngine;

// Puts a prompt over everything the player could use. Greyed until he's close
// enough, gone once it's been used.
[DefaultExecutionOrder(200)]   // after the camera has moved
public class InteractPrompts : MonoBehaviour
{
    [SerializeField] PlayerInteractor interactor;
    [SerializeField] InteractPrompt promptPrefab;
    [SerializeField] float height = 2f;

    readonly List<InteractPrompt> prompts = new List<InteractPrompt>();
    Camera cam;
    string keyName;

    void Start()
    {
        cam = Camera.main;
        keyName = interactor.KeyName;   // TODO: refresh after a rebind (week 8)
    }

    void LateUpdate()
    {
        int used = 0;

        foreach (IInteractable target in interactor.Nearby)
        {
            Vector3 screen = cam.WorldToScreenPoint(target.PromptPosition + Vector3.up * height);
            if (screen.z < 0f) continue;   // behind the camera

            if (used == prompts.Count) prompts.Add(Instantiate(promptPrefab, transform));
            InteractPrompt prompt = prompts[used++];

            prompt.gameObject.SetActive(true);
            prompt.transform.position = new Vector3(screen.x, screen.y, 0f);

            // only the one E would actually press lights up
            prompt.Show(keyName, target.Prompt, target == interactor.Current);
        }

        for (int i = used; i < prompts.Count; i++)
            prompts[i].gameObject.SetActive(false);
    }
}