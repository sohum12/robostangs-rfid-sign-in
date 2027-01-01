using System;
using System.Linq;

namespace RFIDAttendance
{
    /// <summary>
    /// Reads the text on a badge: first name, last name, ID number, access level.
    /// </summary>
    public static class BadgeParser
    {
        public static bool TryParse(string tagData, out string firstName, out string lastName, out string employeeId, out string accessLevel)
        {
            firstName = lastName = employeeId = accessLevel = "";

            string[] parts = tagData.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            // The ID is the first all-digit field after at least two name fields.
            // Finding it this way lets a name have more than two words.
            int idIndex = -1;
            for (int i = 2; i < parts.Length; i++)
            {
                if (parts[i].All(char.IsDigit))
                {
                    idIndex = i;
                    break;
                }
            }

            // There must be an ID, and an access level after it.
            if (idIndex == -1 || idIndex + 1 >= parts.Length) return false;

            string[] names = parts.Take(idIndex).ToArray();
            if (!names.All(IsNamePart)) return false;

            // The badge doesn't mark where the first name ends, so the last word is the last name.
            firstName = string.Join(" ", names.Take(names.Length - 1));
            lastName = names[names.Length - 1];
            employeeId = parts[idIndex];
            accessLevel = parts[idIndex + 1][0].ToString();

            return employeeId != "0000" && accessLevel != "?";
        }

        // Letters, plus the punctuation real names use: O'Brien, Smith-Jones, St. Clair.
        private static bool IsNamePart(string part)
        {
            return part.Any(char.IsLetter)
                && part.All(c => char.IsLetter(c) || c == '-' || c == '\'' || c == '.');
        }
    }
}
