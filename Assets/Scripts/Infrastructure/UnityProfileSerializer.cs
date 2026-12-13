using System;
using TamQuoc.Application;
using UnityEngine;

namespace TamQuoc.Infrastructure
{
    public sealed class UnityProfileSerializer : IProfileSerializer
    {
        public ProfileSnapshot Deserialize(string json)
        {
            try { return JsonUtility.FromJson<ProfileSnapshot>(json); }
            catch (ArgumentException ex) { throw new FormatException("JSON hồ sơ không hợp lệ.", ex); }
        }
        public string Serialize(ProfileSnapshot snapshot) => JsonUtility.ToJson(snapshot, true);
    }
}
