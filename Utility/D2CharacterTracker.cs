using DotNetBungieAPI;
using DotNetBungieAPI.Models.Destiny;
using DotNetBungieAPI.Models;
using DotNetBungieAPI.Models.User;
using DotNetBungieAPI.Service.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Numerics;
using DotNetBungieAPI.Models.Destiny.Definitions.ActivityModes;
using DotNetBungieAPI.Models.Destiny.Components;
using DotNetBungieAPI.Models.Destiny.HistoricalStats;
using Microsoft.VisualBasic.ApplicationServices;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using StellarWatch.Interception.PacketProviders;
using System.Runtime.InteropServices;



// 文件职责：Destiny 2 角色活动跟踪器：通过 Bungie API 查询用户角色、活动历史和当前活动，供主窗口统计活动次数与实例开始时间。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Utility
{
    
    // 类型说明：Bungie 账号与活动跟踪服务；缓存用户角色及活动历史，并在需要时查询最新活动状态。
    public static class D2CharacterTracker
    {
        
        
        // 代码作用：创建 Bungie API 客户端并设置调用所需的 API Key。
        // 软件位置：该成员归属「Destiny 2 角色活动跟踪器：通过 Bungie API 查询用户角色、活动历史和当前活动，供主窗口统计活动次数与实例开始时间。」组件，是该组件在软件运行流程中的具体实现。
        static D2CharacterTracker()
        {
            client = BungieApiBuilder.GetApiClient((c) => c.ClientConfiguration.ApiKey = "2d5a4599c47f48aebeb25465ba8a21dd");
        }

        // 成员说明：Bungie API 客户端：封装对 Bungie 网络服务的请求入口，由静态构造函数初始化 API Key。
        static IBungieClient client;

        // 成员说明：当前 Bungie 用户卡片：保存账号搜索返回的玩家信息，供后续查询角色资料。
        public static UserInfoCard User { get; private set; }
        // 成员说明：当前活动角色数据：缓存活动跟踪逻辑选定的 Destiny 角色活动组件。
        public static DestinyCharacterActivitiesComponent ActiveCharacter { get; set; }
        // 成员说明：账号角色数组：保存该 Bungie 用户的角色组件，供主窗口活动统计和角色遍历。
        public static DestinyCharacterComponent[] UserChars { get; private set; }
        // 成员说明：用户活动历史集合：合并账号各角色当前统计周期内的历史活动，并按时间排序。
        public static List<DestinyHistoricalStatsPeriodGroup> UserActivities { get; private set; }
        // 成员说明：角色活动映射：以角色对象为键保存该角色的活动历史列表，供逐角色统计和计时校准使用。
        public static Dictionary<DestinyCharacterComponent, List<DestinyHistoricalStatsPeriodGroup>> CharacterActivities { get; private set; }

        public static int RaidsCount => 
            User is null || UserActivities is null ? 0 : 
            UserActivities.ToArray()
                .Count(x => 
                    ((Config.Instance.Settings.Tracker_CountRaids && x.ActivityDetails.Mode == DestinyActivityModeType.Raid) || 
                    (Config.Instance.Settings.Tracker_CountDungeons && x.ActivityDetails.Mode == DestinyActivityModeType.Dungeon)) &&
                x.Values.TryGetValue("completed", out var c) && c.BasicValue.Value > 0);

        // 成员说明：已解析的 Bungie 名称：保存成功查询用户后的显示名称部分，不含名称代码。
        public static string BungieName { get; private set; }
        // 成员说明：Bungie 名称代码：保存账号名称末尾的数字代码，与 BungieName 组合后可再次写回设置。
        public static short Delimeter { get; private set; }
        static DateTime reset;

        
        
        // 代码作用：从全局设置读取 BungieName#Code 格式的账号标识，验证格式后调用账号查询流程。
        // 软件位置：该成员归属「Destiny 2 角色活动跟踪器：通过 Bungie API 查询用户角色、活动历史和当前活动，供主窗口统计活动次数与实例开始时间。」组件，是该组件在软件运行流程中的具体实现。
        public static async Task<bool> TryLoadFromConfig()
        {
            if (Config.Instance.Settings.Tracker_BungieName is null) return false;

            Regex validation = new Regex(@"(.+?)#(\d{1,4})");
            var m = validation.Match(Config.Instance.Settings.Tracker_BungieName);
            if (!m.Success) return false;

            return await TrySetUser(m.Groups[1].Value, short.Parse(m.Groups[2].Value));
        }

        
        
        // 代码作用：通过 Bungie Name 和代码查找用户，读取角色及活动组件，并汇总每个角色在当前重置周期内的活动历史。
        // 软件位置：该成员归属「Destiny 2 角色活动跟踪器：通过 Bungie API 查询用户角色、活动历史和当前活动，供主窗口统计活动次数与实例开始时间。」组件，是该组件在软件运行流程中的具体实现。
        public static async Task<bool> TrySetUser(string name, short delimeter)
        {
            var playerResult = await client.ApiAccess.Destiny2.SearchDestinyPlayerByBungieName(BungieMembershipType.All, new DotNetBungieAPI.Models.Requests.ExactSearchRequest() { DisplayName = name, DisplayNameCode = delimeter });
            if (!playerResult.Response.Any())
            {
                Logger.Debug("user not found");
                return false;
            }

            var user = playerResult.Response.First();
            var profileData = await client.ApiAccess.Destiny2.GetProfile(user.MembershipType, user.MembershipId, 
                new DestinyComponentType[] { DestinyComponentType.Characters, DestinyComponentType.CharacterActivities });

            if (!profileData.Response.CharacterActivities.Data.Any())
            {
                Logger.Debug("private profile");
                return false;
            }

            User = user;
            BungieName = name;
            Delimeter = delimeter;
            UserChars = new DestinyCharacterComponent[profileData.Response.Characters.Data.Count];
            CharacterActivities = new();

            reset = DateTime.UtcNow.Date.AddHours(17);
            if (reset > DateTime.UtcNow)
                reset -= TimeSpan.FromDays(1);

            int i = 0;
            foreach (var character in profileData.Response.Characters.Data.Values)
            {
                UserChars[i++] = character;
                var activitiesResponse = await client.ApiAccess.Destiny2.GetActivityHistory(user.MembershipType, user.MembershipId, character.CharacterId, 100);
                CharacterActivities[character] = activitiesResponse.Response.Activities
                    .Where(x => x.Period > reset)
                    .OrderByDescending(x => x.Period).ToList();
            }

            UserActivities = CharacterActivities
                .SelectMany(x => x.Value)
                .OrderByDescending(x => x.Period).ToList();

            Config.Instance.Settings.Tracker_BungieName = BungieName + "#" + delimeter;
            return true;
        }

        static List<DateTime> usedStarts = new List<DateTime>();
        
        
        // 代码作用：按顺序更新活动历史与当前活动；在活动开始时间和网络 Provider 的实例开始时间之间进行校准。
        // 软件位置：该成员归属「Destiny 2 角色活动跟踪器：通过 Bungie API 查询用户角色、活动历史和当前活动，供主窗口统计活动次数与实例开始时间。」组件，是该组件在软件运行流程中的具体实现。
        public static async Task Update()
        {
            await UpdateHistory();
            await UpdateCurrent();

            if (ActiveCharacter is null)
            {
                Logger.Debug("no active char");
                return; 
            }

            var savedTime = UserActivities.Any() ? UserActivities.First().Period.ToLocalTime().AddSeconds(5) : DateTime.MinValue;
            var apiTime = ActiveCharacter.DateActivityStarted.ToLocalTime();

            if (savedTime > apiTime)
            {
                Logger.Debug("saved > api");
                return;
            }

            if (XboxProvider.InstanceStarted != DateTime.MinValue && XboxProvider.InstanceStarted != apiTime && !usedStarts.Contains(apiTime))
            {
                XboxProvider.InstanceStarted = apiTime;
                Logger.Debug($"Saved: {savedTime}");
                usedStarts.Add(apiTime);
            }
        }

        static DateTime lastActivityHistoryUpdate = DateTime.MinValue;
        
        
        // 代码作用：按节流间隔刷新每个角色最近的活动记录，去重并按时间倒序重建用户活动列表。
        // 软件位置：该成员归属「Destiny 2 角色活动跟踪器：通过 Bungie API 查询用户角色、活动历史和当前活动，供主窗口统计活动次数与实例开始时间。」组件，是该组件在软件运行流程中的具体实现。
        static async Task UpdateHistory()
        {
            if (User is null && !await TryLoadFromConfig())
                return;

            if (lastActivityHistoryUpdate + TimeSpan.FromMinutes(0.5) > DateTime.Now) return;
            lastActivityHistoryUpdate = DateTime.Now;

            try
            {
                foreach (var character in UserChars)
                {
                    var activitiesResponse = await client.ApiAccess.Destiny2.GetActivityHistory(User.MembershipType, User.MembershipId, character.CharacterId, 15);
                    CharacterActivities[character].InsertRange(0, activitiesResponse.Response.Activities);
                    CharacterActivities[character] = CharacterActivities[character]
                        .Where(x => x.Period > reset)
                        .DistinctBy(x => x.ActivityDetails.InstanceId)
                        .OrderByDescending(x => x.Period).ToList();
                }

                UserActivities = CharacterActivities
                    .SelectMany(x => x.Value)
                    .OrderByDescending(x => x.Period).ToList();
            }
            catch (Exception e)
            {
                Logger.Error(e);
            }
        }

        static DateTime lastCurrentActivityUpdate = DateTime.MinValue;
        
        
        // 代码作用：按节流间隔查询用户当前角色活动组件，选取具有有效当前活动哈希的角色作为 ActiveCharacter。
        // 软件位置：该成员归属「Destiny 2 角色活动跟踪器：通过 Bungie API 查询用户角色、活动历史和当前活动，供主窗口统计活动次数与实例开始时间。」组件，是该组件在软件运行流程中的具体实现。
        static async Task UpdateCurrent()
        {
            if (User is null && !await TryLoadFromConfig())
                return;

            if (lastCurrentActivityUpdate + TimeSpan.FromMinutes(0.25) > DateTime.Now) return;
            lastCurrentActivityUpdate = DateTime.Now;

            try
            {
                var profileData = await client.ApiAccess.Destiny2.GetProfile(User.MembershipType, User.MembershipId, new DestinyComponentType[] { DestinyComponentType.CharacterActivities });
                ActiveCharacter = profileData.Response.CharacterActivities.Data.Values.FirstOrDefault(x => x.CurrentActivity.HasValidHash);
            }
            catch (Exception e)
            {
                Logger.Error(e);
            }
        }
    }
}
