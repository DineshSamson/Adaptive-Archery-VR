using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneLoader : MonoBehaviour
{
    public static string TargetScene = "GameScene";

    [SerializeField] Image progressFill;      // optional
    [SerializeField] CanvasGroup blackFade;   // optional fade (see note)
    [SerializeField] float waitTime = 2f;

    IEnumerator Start()
    {
        float t0 = Time.unscaledTime;

        var op = SceneManager.LoadSceneAsync(TargetScene);
        op.allowSceneActivation = false;

        // wait until the scene is ready AND at least 2 seconds have passed
        while (op.progress < 0.9f || Time.unscaledTime - t0 < waitTime)
        {
            if (progressFill)
                progressFill.fillAmount = Mathf.Clamp01(op.progress / 0.9f);
            yield return null;
        }

        if (progressFill) progressFill.fillAmount = 1f;

        // optional: quick fade to black before switching
        if (blackFade)
        {
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                blackFade.alpha = t / 0.3f;
                yield return null;
            }
            blackFade.alpha = 1f;
        }

        op.allowSceneActivation = true;   // game scene takes over, loading screen is gone
    }
}