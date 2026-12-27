// <copyright file="IllusionTempleStartConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;

/// <summary>
/// The Illusion temple start configuration.
/// </summary>
public class IllusionTempleStartConfiguration : MiniGameStartConfiguration
{
    /// <summary>
    /// Gets the default configuration for Illusion Temple.
    /// </summary>
    public static IllusionTempleStartConfiguration Default =>
        new()
        {
            PreStartMessageDelay = TimeSpan.Zero,

            // OpenMU-YANG: Add zh-CN default event announcement.
            EntranceOpenedMessage = "Illusion Temple entrance is open and closes in {0} minute(s).||zh-CN=幻影寺院入口已开放，将在 {0} 分钟后关闭。",
            EntranceClosedMessage = "Illusion Temple entrance closed.||zh-CN=幻影寺院入口已关闭。",
            TaskDuration = TimeSpan.FromMinutes(15),
            Timetable = GenerateTimeSequence(TimeSpan.FromHours(4), startLimit: new TimeOnly(3, 30)).ToList(),
        };
}