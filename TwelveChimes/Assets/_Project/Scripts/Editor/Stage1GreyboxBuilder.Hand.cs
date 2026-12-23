using System.Linq;
using TwelveChimes.Core;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    // Phase 9, item 8: whoever notices Momiq picks him up and puts him back at the checkpoint.
    public static partial class Stage1GreyboxBuilder
    {
        private static void BuildCatchHand()
        {
            var hand = new GameObject("CatchHand").AddComponent<CatchHand>();
            var so = new SerializedObject(hand);
            so.FindProperty("walls").intValue = (1 << LayerClimbable) | (1 << LayerObstacle);
            (string person, string skin, string sleeve, string nails, float size, bool longSleeve)[] all =
            {
                ("Grandma", "RM_SkinOld", "RM_Cardigan", "RM_Nails", 0.98f, true), ("Mom", "RM_Skin", "RM_IkatMom", "RM_Lips", 1f, false),
                ("Guest", "RM_Skin", "RM_IkatAunt", "RM_Lips", 1f, false), ("Laylo", "RM_SkinYoung", "RM_IkatLaylo", "RM_Nails", 0.78f, false),
            };
            Finish("RM_Nails", new Color(0.97f, 0.78f, 0.7f), 0.7f);
            SerializedProperty owners = so.FindProperty("owners");
            owners.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                SerializedProperty owner = owners.GetArrayElementAtIndex(i);
                owner.FindPropertyRelative("person").objectReferenceValue = Object.FindObjectsByType<PersonLook>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .First(p => p.name == all[i].person).gameObject;
                owner.FindPropertyRelative("skin").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{all[i].skin}.mat");
                owner.FindPropertyRelative("sleeve").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{all[i].sleeve}.mat");
                owner.FindPropertyRelative("nails").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{all[i].nails}.mat");
                owner.FindPropertyRelative("size").floatValue = all[i].size;
                owner.FindPropertyRelative("longSleeve").boolValue = all[i].longSleeve;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            SetRef(Object.FindFirstObjectByType<CheckpointManager>(), "hand", hand);
        }
    }
}
