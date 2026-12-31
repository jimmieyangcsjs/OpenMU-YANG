// <copyright file="AdminZhCnOverlayWebTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Localization;

using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Web.AdminPanel.Components.Layout;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Verifies Blazor rendering of the fork-isolated Simplified Chinese overlay.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AdminZhCnOverlayWebTests
{
    /// <summary>
    /// Ensures <see cref="EditShell"/> displays the localized type description in Simplified Chinese.
    /// </summary>
    [Test]
    public void EditShellRendersTypeDescriptionInZhCn()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");
            using var context = new BunitContext();
            context.Services.AddSingleton<NavigationHistory>();
            var model = new GameConfiguration();
            var component = context.Render<EditShell>(parameters => parameters
                .Add(p => p.Model, model)
                .Add(p => p.ModelType, typeof(GameConfiguration)));
            Assert.That(component.Find("p.text-muted").TextContent, Does.Contain("全局游戏核心配置"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    /// <summary>
    /// Ensures <see cref="TextField"/> shows a Chinese hint for pure-string entity names while keeping the raw value.
    /// </summary>
    [Test]
    public void TextFieldShowsHintForItemStatProfileWithoutChangingStoredValue()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");
            using var context = new BunitContext();
            context.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();
            var profile = new ItemStatProfile { Name = "armor" };
            var component = context.Render<CascadingValue<EditContext>>(parameters => parameters
                .Add(c => c.Value, new EditContext(profile))
                .AddChildContent<TextField>(f => f
                    .Add(x => x.Value, profile.Name)
                    .Add(x => x.ValueExpression, () => profile.Name)
                    .Add(x => x.ValueChanged, v => profile.Name = v)));
            Assert.That(component.Find("input").GetAttribute("value"), Is.EqualTo("armor"));
            Assert.That(component.Find(".form-text").TextContent, Is.EqualTo("armor（防具公式）"));
            Assert.That(profile.Name, Is.EqualTo("armor"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    /// <summary>
    /// Ensures <see cref="ToastService"/> translates common admin error messages in Simplified Chinese only.
    /// </summary>
    [Test]
    public void ToastServiceTranslatesAdminErrorsInZhCn()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            using var service = new ToastService();
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");
            service.ShowError("Account not found.");
            Assert.That(service.Toasts.Single().Message, Is.EqualTo("未找到该账号。"));

            service.Clear();
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            service.ShowError("Account not found.");
            Assert.That(service.Toasts.Single().Message, Is.EqualTo("Account not found."));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
