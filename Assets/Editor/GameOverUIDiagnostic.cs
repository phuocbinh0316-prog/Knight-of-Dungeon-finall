#if UNITY_EDITOR
using System.Text;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class GameOverUIDiagnostic
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/map 1.unity", OpenSceneMode.Single);
        HorrorUITheme.ApplyToAllScenePanels();
        var gameOver = GameObject.Find("GameOverUI");
        if (gameOver == null)
        {
            foreach (var rt in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rt.name == "GameOverUI") { gameOver = rt.gameObject; break; }
        }
        HorrorUITheme.ApplyGameEndPanel(gameOver);
        var all = Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var log = new StringBuilder();
        foreach (var rt in all)
        {
            if (rt.name != "GameOverUI" && rt.name != "PausePanel") continue;
            log.AppendLine($"ROOT {rt.name} active={rt.gameObject.activeSelf} scale={rt.localScale} size={rt.sizeDelta} anchors={rt.anchorMin}/{rt.anchorMax}");
            Dump(rt, log, 1);
        }
        var pause = FindRect(all, "PausePanel");
        var over = FindRect(all, "GameOverUI");
        if (pause == null || over == null || Vector2.Distance(pause.sizeDelta, over.sizeDelta) > 0.1f ||
            Vector3.Distance(pause.localScale, over.localScale) > 0.001f)
            throw new System.InvalidOperationException("GameOver panel does not match Pause panel size/scale");
        foreach (var button in over.GetComponentsInChildren<Button>(true))
        {
            var brt = button.GetComponent<RectTransform>();
            var label = button.GetComponentInChildren<TMP_Text>(true);
            Debug.Log($"[GameOverUIButton] {button.name} size={brt?.sizeDelta} scale={brt?.localScale} label={label?.text} min={label?.fontSizeMin} max={label?.fontSizeMax}");
            if (brt == null || brt.sizeDelta.x < 450f || brt.sizeDelta.y < 110f || label == null || label.fontSizeMax < 45f)
                throw new System.InvalidOperationException("GameOver button/text is smaller than Pause target");
        }
        Debug.Log("[GameOverUIValidation] PASS — GameOver panel scale, buttons and typography match Pause UI.");
        Debug.Log("[GameOverUIDiagnostic]\n" + log);
    }

    private static RectTransform FindRect(RectTransform[] all, string name)
    {
        foreach (var rt in all) if (rt.name == name) return rt;
        return null;
    }

    private static void Dump(Transform root, StringBuilder log, int depth)
    {
        foreach (Transform child in root)
        {
            var rt = child as RectTransform;
            var tmp = child.GetComponent<TMP_Text>();
            var text = child.GetComponent<Text>();
            log.Append(' ', depth * 2)
               .Append(child.name)
               .Append($" active={child.gameObject.activeSelf}")
               .Append(rt != null ? $" pos={rt.anchoredPosition} size={rt.sizeDelta} scale={rt.localScale} anchors={rt.anchorMin}/{rt.anchorMax}" : "")
               .Append(child.GetComponent<Button>() != null ? " [BUTTON]" : "")
               .Append(tmp != null ? $" [TMP='{tmp.text}']" : "")
               .Append(text != null ? $" [TEXT='{text.text}']" : "")
               .AppendLine();
            Dump(child, log, depth + 1);
        }
    }
}
#endif
