// <copyright file="DevilSquareStartConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;

/// <summary>
/// The devil square start configuration.
/// </summary>
public class DevilSquareStartConfiguration : MiniGameStartConfiguration
{
    /// <summary>
    /// Gets the default configuration for devil square.
    /// </summary>
    public static DevilSquareStartConfiguration Default =>
        new()
        {
            PreStartMessageDelay = TimeSpan.Zero,

            // OpenMU-YANG: Add zh-CN default event announcement.
            EntranceOpenedMessage = "Devil Square entrance is open and closes in {0} minute(s).||zh-CN=恶魔广场入口已开放，将在 {0} 分钟后关闭。",
            EntranceClosedMessage = "Devil Square entrance closed.||zh-CN=恶魔广场入口已关闭。",
            TaskDuration = TimeSpan.FromMinutes(25),
            Timetable = PeriodicTaskConfiguration.GenerateTimeSequence(TimeSpan.FromMinutes(240)).ToList(),
        };
}