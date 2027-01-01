// <copyright file="ShowCraftingFormulaPreviewPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.NPC;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Sends authoritative crafting formula breakdowns (<c>F3 73</c>) to clients supporting the Mix Workbench protocol.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ShowCraftingFormulaPreviewPlugIn_Name), Description = nameof(PlugInResources.ShowCraftingFormulaPreviewPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("6DA63D47-440D-4A04-A610-319E1EFD0A16")]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
public class ShowCraftingFormulaPreviewPlugIn : IShowCraftingFormulaPreviewPlugIn
{
    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShowCraftingFormulaPreviewPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public ShowCraftingFormulaPreviewPlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc />
    public async ValueTask ShowCraftingFormulaPreviewAsync(CraftingRateBreakdown breakdown)
    {
        if (this._player.Connection is not { Connected: true } connection)
        {
            return;
        }

        int WritePacket()
        {
            var length = CraftingFormulaPreviewCodec.GetFormulaPreviewLength(breakdown);
            var span = connection.Output.GetSpan(length)[..length];
            return CraftingFormulaPreviewCodec.WriteFormulaPreview(span, breakdown);
        }

        await connection.SendAsync(WritePacket).ConfigureAwait(false);
    }
}
