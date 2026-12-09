using System.IO;
using TwelveChimes.Core;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Tools > Twelve Chimes > Save File: show or delete the autosave, so testing can start at
    /// 7 PM again without hunting for the file.
    /// </summary>
    public static class SaveFileMenu
    {
        // Must match SaveSystem's default File Name.
        private const string FileName = "save.json";
        private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        [MenuItem("Tools/Twelve Chimes/Save File/Show in Finder")]
        public static void Show()
        {
            if (File.Exists(FilePath)) EditorUtility.RevealInFinder(FilePath);
            else EditorUtility.DisplayDialog("Twelve Chimes", $"There is no save file yet.\n\nIt will be written to:\n{FilePath}\nwhen Momiq reaches a checkpoint.", "OK");
        }

        [MenuItem("Tools/Twelve Chimes/Save File/Delete (start at 7 PM)")]
        public static void Delete()
        {
            if (!File.Exists(FilePath))
            {
                EditorUtility.DisplayDialog("Twelve Chimes", "There is no save file. The game already starts at 7 PM.", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Twelve Chimes", $"Delete the save file?\n\n{FilePath}\n\nThe next Play starts at 7 PM under the tree. This cannot be undone.", "Delete", "Cancel"))
                return;
            SaveSystem.DeleteFile(FilePath);
            Debug.Log("Twelve Chimes: save file deleted.");
        }
    }
}
