using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class DominoStarterUI : MonoBehaviour
{
    [SerializeField] private DominoSandboxBuilder builder;
    [SerializeField] private Button startButton;

    private bool canClick = true;

    private void OnEnable()
    {
        StartCoroutine(EnableButtonNextFrame());
    }

    private IEnumerator EnableButtonNextFrame()
    {
        canClick = false;

        yield return null;
        yield return new WaitForEndOfFrame();

        if (startButton != null)
        {
            startButton.Select();
            EventSystem.current?.SetSelectedGameObject(startButton.gameObject);
        }

        canClick = true;
    }

    public void StartDomino()
    {
        if (!canClick)
            return;

        if (builder == null)
        {
            Debug.LogError("DominoSandboxBuilder referansý eksik.");
            return;
        }

        builder.StartDominoChain();
    }
}