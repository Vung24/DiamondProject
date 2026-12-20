using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DongA.GameDatas
{
    [Serializable]
    public class ChallengeSaveData
    {
        private const string PrefKey = "DailyChallengeSaveData";
        private const string DateFormat = "yyyy-MM-dd";
        private const string MonthFormat = "yyyy-MM";

        public List<string> completedDates = new List<string>();
        // Legacy field kept so existing JSON can still be loaded safely.
        public List<int> claimedMilestones = new List<int>();
        public List<string> claimedMilestoneKeys = new List<string>();

        public static ChallengeSaveData Load()
        {
            if (PlayerPrefs.HasKey(PrefKey))
            {
                string json = PlayerPrefs.GetString(PrefKey);
                try
                {
                    ChallengeSaveData data = JsonUtility.FromJson<ChallengeSaveData>(json);
                    if (data != null)
                    {
                        if (data.completedDates == null) data.completedDates = new List<string>();
                        if (data.claimedMilestones == null) data.claimedMilestones = new List<int>();
                        if (data.claimedMilestoneKeys == null) data.claimedMilestoneKeys = new List<string>();
                        return data;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("Error loading ChallengeSaveData: " + e.Message);
                }
            }
            return new ChallengeSaveData();
        }

        public void Save()
        {
            string json = JsonUtility.ToJson(this);
            PlayerPrefs.SetString(PrefKey, json);
            PlayerPrefs.Save();
        }

        public bool CompleteDate(string dateStr)
        {
            if (!TryParseDate(dateStr, out DateTime date)) return false;

            string canonicalDate = date.ToString(DateFormat, CultureInfo.InvariantCulture);
            if (completedDates.Contains(canonicalDate)) return false;

            completedDates.Add(canonicalDate);
            Save();
            return true;
        }

        public int GetCompletedCount(DateTime month)
        {
            string monthPrefix =
                month.ToString(MonthFormat, CultureInfo.InvariantCulture) + "-";
            var uniqueDates = new HashSet<string>();

            foreach (string dateStr in completedDates)
            {
                if (string.IsNullOrEmpty(dateStr) ||
                    !dateStr.StartsWith(monthPrefix, StringComparison.Ordinal) ||
                    !TryParseDate(dateStr, out DateTime parsedDate))
                    continue;

                uniqueDates.Add(parsedDate.ToString(DateFormat, CultureInfo.InvariantCulture));
            }

            return uniqueDates.Count;
        }

        public bool ClaimMilestone(DateTime month, int milestone)
        {
            string key = GetMilestoneKey(month, milestone);
            if (claimedMilestoneKeys.Contains(key)) return false;

            claimedMilestoneKeys.Add(key);
            Save();
            return true;
        }

        public bool IsMilestoneClaimed(DateTime month, int milestone) =>
            claimedMilestoneKeys.Contains(GetMilestoneKey(month, milestone));

        public bool IsDateCompleted(DateTime date) =>
            completedDates.Contains(date.ToString(DateFormat, CultureInfo.InvariantCulture));

#if UNITY_EDITOR
        public void DebugSetMonthProgress(DateTime month, int completedCount, bool resetClaims)
        {
            month = new DateTime(month.Year, month.Month, 1);
            int maxDays = Math.Min(
                DongA.UI.ChallengeProgress.MaxProgressDays,
                DateTime.DaysInMonth(month.Year, month.Month));
            completedCount = Mathf.Clamp(completedCount, 0, maxDays);

            string monthPrefix =
                month.ToString(MonthFormat, CultureInfo.InvariantCulture) + "-";
            completedDates.RemoveAll(dateStr =>
                !string.IsNullOrEmpty(dateStr) &&
                dateStr.StartsWith(monthPrefix, StringComparison.Ordinal));

            for (int day = 1; day <= completedCount; day++)
            {
                completedDates.Add(
                    new DateTime(month.Year, month.Month, day)
                        .ToString(DateFormat, CultureInfo.InvariantCulture));
            }

            if (resetClaims)
            {
                string claimPrefix =
                    month.ToString(MonthFormat, CultureInfo.InvariantCulture) + ":";
                claimedMilestoneKeys.RemoveAll(key =>
                    !string.IsNullOrEmpty(key) &&
                    key.StartsWith(claimPrefix, StringComparison.Ordinal));
            }

            Save();
        }
#endif

        public static bool TryParseDate(string dateStr, out DateTime date) =>
            DateTime.TryParseExact(
                dateStr,
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out date);

        private static string GetMilestoneKey(DateTime month, int milestone) =>
            $"{month.ToString(MonthFormat, CultureInfo.InvariantCulture)}:{milestone}";
    }
}
