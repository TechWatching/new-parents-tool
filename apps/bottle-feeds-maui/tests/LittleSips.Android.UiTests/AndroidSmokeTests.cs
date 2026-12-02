using OpenQA.Selenium;
using OpenQA.Selenium.Appium;
using OpenQA.Selenium.Appium.Android;

namespace LittleSips.Android.UiTests;

public sealed class AndroidSmokeTests
{
    [Fact]
    public void RecordsBottleAndUpdatesSummary()
    {
        var serverUrl = Environment.GetEnvironmentVariable("APPIUM_SERVER_URL");
        var appPath = Environment.GetEnvironmentVariable("LITTLE_SIPS_APK");
        if (string.IsNullOrWhiteSpace(serverUrl) || string.IsNullOrWhiteSpace(appPath))
        {
            return;
        }

        var options = new AppiumOptions
        {
            PlatformName = "Android",
            AutomationName = "UiAutomator2",
        };
        options.AddAdditionalAppiumOption("app", Path.GetFullPath(appPath));
        options.AddAdditionalAppiumOption("appPackage", "app.techwatching.littlesips");
        options.AddAdditionalAppiumOption("autoGrantPermissions", true);

        using var driver = new AndroidDriver(
            new Uri(serverUrl),
            options,
            TimeSpan.FromSeconds(90));
        var amount = driver.FindElement(By.XPath("//android.widget.EditText[@hint='Amount (ml)']"));
        amount.SendKeys("120");
        driver.FindElement(By.XPath("//android.widget.Button[@text='Save bottle']")).Click();

        Assert.NotNull(driver.FindElement(By.XPath("//*[contains(@text, '1 bottle') and contains(@text, '120 ml')]")));
    }
}
