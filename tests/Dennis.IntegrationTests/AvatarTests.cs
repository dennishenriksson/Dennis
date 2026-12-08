using System.Net;
using System.Text.RegularExpressions;
using Dennis.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace Dennis.IntegrationTests;

[Collection("Dennis")]
public class AvatarTests(DennisWebApplicationFactory factory)
{
    [Fact]
    public async Task AvatarEndpoint_RejectsAnonymous()
    {
        var memberId = await GetUserIdAsync(DennisWebApplicationFactory.MemberEmail);
        var anonymous = factory.CreateBrowserClient();

        var response = await anonymous.GetAsync($"/account/avatar/{memberId}");

        Assert.True(response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized);
        Assert.NotEqual("image/webp", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task UploadedAvatar_IsVisibleToSelfAndOwner_ButNotOtherUsers()
    {
        var memberId = await GetUserIdAsync(DennisWebApplicationFactory.MemberEmail);
        var member = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);

        var token = await member.GetAntiforgeryTokenAsync("/account/profile");
        using var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new ByteArrayContent(CreatePng()), "avatar", "me.png" },
        };
        var upload = await member.PostAsync("/account/profile?handler=UploadAvatar", form);
        Assert.Equal(HttpStatusCode.Redirect, upload.StatusCode);

        // The refreshed cookie exposes the new avatar in the layout.
        var profileHtml = await member.GetStringAsync("/account/profile");
        Assert.Matches(new Regex($"/account/avatar/{memberId}\\?v=\\d+"), profileHtml);

        var own = await member.GetAsync($"/account/avatar/{memberId}");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal("image/webp", own.Content.Headers.ContentType?.MediaType);

        var owner = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.OwnerEmail, DennisWebApplicationFactory.OwnerPassword);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/account/avatar/{memberId}")).StatusCode);

        var outsider = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.OutsiderEmail, DennisWebApplicationFactory.OutsiderPassword);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/account/avatar/{memberId}")).StatusCode);
    }

    [Fact]
    public async Task RegularUser_CannotUploadAvatarForOthersViaAdmin()
    {
        var ownerId = await GetUserIdAsync(DennisWebApplicationFactory.OwnerEmail);
        var member = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);
        var token = await member.GetAntiforgeryTokenAsync("/account/profile");

        using var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new ByteArrayContent(CreatePng()), "avatar", "x.png" },
        };
        var response = await member.PostAsync($"/admin/users/edit/{ownerId}?handler=UploadAvatar", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/denied", response.Headers.Location?.ToString());
    }

    private async Task<string> GetUserIdAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return (await userManager.FindByEmailAsync(email))!.Id;
    }

    private static byte[] CreatePng()
    {
        using var bitmap = new SKBitmap(64, 48);
        bitmap.Erase(SKColors.CornflowerBlue);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}
