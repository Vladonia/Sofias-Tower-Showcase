#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

public class ScreenshotCapture : MonoBehaviour
{
    [SerializeField] private Key hotkey = Key.F12;
    [SerializeField] private string folderName = "Screenshots";

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current[hotkey].wasPressedThisFrame)
        {
            string dirPath = Path.Combine(Directory.GetCurrentDirectory(), folderName);
            if (!Directory.Exists(dirPath))
            {
                Directory.CreateDirectory(dirPath);
            }

            string fileName = $"SofiasTower_{Screen.width}x{Screen.height}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png";
            string fullPath = Path.Combine(dirPath, fileName);

            ScreenCapture.CaptureScreenshot(fullPath, 1);
            Debug.Log($"[Screenshot] Сохранено: {fullPath}");
        }
    }
}
#endif