using DongA.UI;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(RewardData))]
public class LoginRewardDataEditor : PropertyDrawer
{
    private const float Spacing = 2f;

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        SerializedProperty quantity = property.FindPropertyRelative("quantity");
        SerializedProperty sprite = property.FindPropertyRelative("sprite");
        SerializedProperty type = property.FindPropertyRelative("type");
        SerializedProperty boosterType = property.FindPropertyRelative("boosterType");
        SerializedProperty durationMinutes = property.FindPropertyRelative("durationMinutes");

        LoginRewardType rewardType = (LoginRewardType)type.enumValueIndex;
        bool usesQuantity = rewardType != LoginRewardType.InfiniteLife;
        Rect row = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        EditorGUI.PropertyField(row, sprite);
        row.y += EditorGUIUtility.singleLineHeight + Spacing;
        if (usesQuantity)
        {
            EditorGUI.PropertyField(row, quantity);
            row.y += EditorGUIUtility.singleLineHeight + Spacing;
        }
        EditorGUI.PropertyField(row, type);

        if (rewardType == LoginRewardType.Booster)
        {
            row.y += EditorGUIUtility.singleLineHeight + Spacing;
            EditorGUI.PropertyField(row, boosterType);
        }
        else if (rewardType == LoginRewardType.InfiniteLife)
        {
            row.y += EditorGUIUtility.singleLineHeight + Spacing;
            EditorGUI.PropertyField(row, durationMinutes, new GUIContent("Duration Minutes"));
        }

        EditorGUI.EndProperty();
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        SerializedProperty type = property.FindPropertyRelative("type");
        LoginRewardType rewardType = (LoginRewardType)type.enumValueIndex;
        int visibleRows = 3; // sprite + type + quantity/duration
        if (rewardType == LoginRewardType.Booster)
            visibleRows = 4; // sprite + quantity + type + booster type
        return visibleRows * EditorGUIUtility.singleLineHeight + (visibleRows - 1) * Spacing;
    }
}
