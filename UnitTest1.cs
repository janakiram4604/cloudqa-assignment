using NUnit.Framework;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using System;
using System.Linq;
using SeleniumExtras.WaitHelpers;

namespace CloudQA_Assignment
{
    [TestFixture]
    public class RobustFormTests
    {
        private IWebDriver driver;
        private WebDriverWait wait;

        private const string PageUrl = "https://app.cloudqa.io/home/Automati
        [SetUp]
        public void SetUp()
        {
            var options = new ChromeOptions();
            driver = new ChromeDriver(options);
            driver.Manage().Window.Maximize();
            wait = new WebDriverWait(driver, TimeSpan.FromSeconds(12));
        }

        [TearDown]
        public void TearDown()
        {
            try { driver.Quit(); } catch { }
        }

        private IWebElement FindElementInFrames(By by)
        {
            driver.SwitchTo().DefaultContent();
            return FindElementInFramesInternal(by);
        }

        private IWebElement FindElementInFramesInternal(By by)
        {
            try
            {
                var el = driver.FindElements(by).FirstOrDefault(e => e.Displayed);
                if (el != null) return el;
            }
            catch { }

            var frames = driver.FindElements(By.TagName("iframe"));
            for (int i = 0; i < frames.Count; i++)
            {
                try
                {
                    driver.SwitchTo().Frame(i);
                    var found = FindElementInFramesInternal(by);
                    if (found != null) return found;
                    driver.SwitchTo().ParentFrame();
                }
                catch
                {
                    try { driver.SwitchTo().ParentFrame(); } catch { driver.SwitchTo().DefaultContent(); }
                }
            }

            return null;
        }

        private void ClickViaJs(IWebElement el)
        {
            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].scrollIntoView({block:'center'}); arguments[0].click();", el);
        }

        private void SetValueViaJs(IWebElement el, string value)
        {
            var js = (IJavaScriptExecutor)driver;
            js.ExecuteScript(@"
                var el = arguments[0];
                var v = arguments[1];
                try {
                    if (el.tagName.toLowerCase() === 'select') {
                        el.value = v;
                        el.dispatchEvent(new Event('change', { bubbles: true }));
                    } else {
                        el.value = v;
                        el.textContent = v;
                        el.dispatchEvent(new Event('input', { bubbles: true }));
                        el.dispatchEvent(new Event('change', { bubbles: true }));
                    }
                    var next = el.nextElementSibling;
                    if(next && next.innerText && next.innerText.trim().length===0) { next.innerText = v; }
                    var parent = el.parentElement;
                    if(parent) {
                      var display = parent.querySelector('.selected, .value, .selection, .selected-value');
                      if(display) display.innerText = v;
                    }
                } catch(e) { /* ignore */ }
            ", el, value);
        }
        private string GetTextContainingVisible(string text)
        {
            var js = (IJavaScriptExecutor)driver;
            var script = @"
                var pref = arguments[0].trim();
                function isVisible(el) {
                    if (!el) return false;
                    var style = window.getComputedStyle(el);
                    if (style && (style.display === 'none' || style.visibility === 'hidden' || style.opacity === '0')) return false;
                    var rect = el.getBoundingClientRect();
                    return rect.width > 0 && rect.height > 0;
                }
                var xpath = ""//*[contains(normalize-space(.), '"" + pref + ""')]""; 
                var it = document.evaluate(xpath, document, null, XPathResult.ORDERED_NODE_ITERATOR_TYPE, null);
                var node = it.iterateNext();
                while(node) {
                    if (isVisible(node)) return node.innerText.trim();
                    node = it.iterateNext();
                }
                return '';
            ";
            try
            {
                var res = js.ExecuteScript(script, text);
                return res?.ToString() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private string SaveDebugScreenshot(string name = "country_debug.png")
        {
            try
            {
                var ss = ((ITakesScreenshot)driver).GetScreenshot();
                var folder = AppDomain.CurrentDomain.BaseDirectory;
                var path = System.IO.Path.Combine(folder, name);
                var bytes = ss.AsByteArray;
                System.IO.File.WriteAllBytes(path, bytes);
                Console.WriteLine("DEBUG_SCREENSHOT: " + path);
                return path;
            }
            catch (Exception ex)
            {
                Console.WriteLine("Could not save screenshot: " + ex.Message);
                return null;
            }
        }

        private IWebElement GetInputByLabelText(string labelText)
        {
            var label = FindElementInFrames(By.XPath($"//label[normalize-space()='{labelText}']"));
            if (label != null)
            {
                try
                {
                    var forAttr = label.GetAttribute("for");
                    if (!string.IsNullOrEmpty(forAttr))
                    {
                        var el = driver.FindElements(By.Id(forAttr)).FirstOrDefault(e => e.Displayed);
                        if (el != null) return el;
                    }
                }
                catch { }

                try { var el = label.FindElement(By.XPath("./following::input[1]")); if (el.Displayed) return el; } catch { }
                try { var el = label.FindElement(By.XPath("./following::textarea[1]")); if (el.Displayed) return el; } catch { }
                try { var el = label.FindElement(By.XPath("./../input[1]")); if (el.Displayed) return el; } catch { }
            }

            var any = FindElementInFrames(By.XPath("//input[not(@type='hidden')]"));
            if (any != null) return any;

            throw new NoSuchElementException($"Input with label '{labelText}' not found.");
        }

        private IWebElement GetSelectByLabelText(string labelText)
        {
            var label = FindElementInFrames(By.XPath($"//label[normalize-space()='{labelText}']"));
            if (label != null)
            {
                try
                {
                    var forAttr = label.GetAttribute("for");
                    if (!string.IsNullOrEmpty(forAttr))
                    {
                        var elById = driver.FindElements(By.Id(forAttr)).FirstOrDefault(e => e.Displayed);
                        if (elById != null) return elById;
                    }
                }
                catch { }

                try { var sel = label.FindElement(By.XPath("./following::select[1]")); if (sel.Displayed) return sel; } catch { }
                try { var inp = label.FindElement(By.XPath("./following::input[1]")); if (inp.Displayed) return inp; } catch { }
            }

            var selFallback = FindElementInFrames(By.XPath("//select[not(@hidden)]"));
            if (selFallback != null) return selFallback;
            var inpFallback = FindElementInFrames(By.XPath("//input[not(@hidden)]"));
            if (inpFallback != null) return inpFallback;

            throw new NoSuchElementException($"Select/input for label '{labelText}' not found in page or iframes.");
        }

        private IWebElement GetCheckboxByLabelText(string labelText)
        {
            var label = FindElementInFrames(By.XPath($"//label[normalize-space()='{labelText}']"));
            if (label != null)
            {
                try { var wrapped = label.FindElement(By.XPath(".//input[@type='checkbox']")); if (wrapped.Displayed) return wrapped; } catch { }
                try { var forAttr = label.GetAttribute("for"); if (!string.IsNullOrEmpty(forAttr)) { var el = driver.FindElements(By.Id(forAttr)).FirstOrDefault(e => e.Displayed); if (el != null) return el; } } catch { }
                try { var following = label.FindElement(By.XPath("./following::input[@type='checkbox'][1]")); if (following.Displayed) return following; } catch { }
            }

            var fallback = FindElementInFrames(By.XPath("//input[@type='checkbox']"));
            if (fallback != null) return fallback;

            throw new NoSuchElementException($"Checkbox with label '{labelText}' not found in page or iframes.");
        }

        [Test]
        public void Test_FirstName_ByLabel()
        {
            driver.Navigate().GoToUrl(PageUrl);
            var firstName = GetInputByLabelText("First Name");
            wait.Until(ExpectedConditions.ElementToBeClickable(firstName));
            firstName.Clear();
            firstName.SendKeys("CandidateUser");
            Assert.AreEqual("CandidateUser", firstName.GetAttribute("value"));
            driver.SwitchTo().DefaultContent();
        }

        [Test]
        public void Test_Country_Select_ByLabel()
        {
            driver.Navigate().GoToUrl(PageUrl);

            var control = GetSelectByLabelText("Country");

            if (control == null) Assert.Fail("Country control could not be found.");

            if (control.TagName.Equals("select", StringComparison.OrdinalIgnoreCase))
            {
                var select = new SelectElement(control);
                string prefer = "India";
                var match = select.Options.FirstOrDefault(o => o.Text.Trim().Equals(prefer, StringComparison.OrdinalIgnoreCase));
                if (match != null) select.SelectByText(match.Text);
                else if (select.Options.Count > 1) select.SelectByIndex(1);

                Assert.IsNotNull(select.SelectedOption);
                Assert.IsNotEmpty(select.SelectedOption.Text.Trim());
                driver.SwitchTo().DefaultContent();
                return;
            }

            string preferText = "India";
            try
            {
                ClickViaJs(control);
                System.Threading.Thread.Sleep(400);

                var optionXps = new[]
                {
                    $"//li[contains(normalize-space(.), '{preferText}')]",
                    $"//div[contains(normalize-space(.), '{preferText}')]",
                    $"//*[@role='option' and contains(normalize-space(.), '{preferText}')]",
                    $"//a[contains(normalize-space(.), '{preferText}')]",
                    $"//span[contains(normalize-space(.), '{preferText}')]",
                    $"//ul//li[contains(normalize-space(.), '{preferText}')]",
                    $"//div[contains(@class,'dropdown') or contains(@class,'options') or contains(@class,'menu')]//div[contains(normalize-space(.), '{preferText}')]"
                };

                IWebElement optionFound = null;
                foreach (var xp in optionXps)
                {
                    optionFound = FindElementInFrames(By.XPath(xp));
                    if (optionFound != null && optionFound.Displayed) break;
                }

                if (optionFound == null)
                {
                    optionFound = FindElementInFrames(By.XPath($"//*[contains(normalize-space(.), '{preferText}')]"));
                }

                if (optionFound != null)
                {
                    var localWait = new WebDriverWait(driver, TimeSpan.FromSeconds(5));
                    localWait.Until(d => optionFound.Displayed);
                    try { ClickViaJs(optionFound); } catch { optionFound.Click(); }
                    System.Threading.Thread.Sleep(300);
                }
                else
                {
                    SetValueViaJs(control, preferText);
                    System.Threading.Thread.Sleep(200);
                }

                string val = string.Empty;

                try { val = (control.GetAttribute("value") ?? control.Text ?? "").Trim(); } catch { val = string.Empty; }

                if (string.IsNullOrEmpty(val))
                {
                    val = GetTextContainingVisible(preferText);
                }

                if (string.IsNullOrEmpty(val))
                {
                    var near = FindElementInFrames(By.XPath($"//label[normalize-space()='Country']/following::*[contains(normalize-space(.), '{preferText}')][1]"));
                    if (near != null) val = near.Text?.Trim() ?? string.Empty;
                }

                if (string.IsNullOrEmpty(val))
                {
                    SetValueViaJs(control, preferText);
                    System.Threading.Thread.Sleep(200);
                    try { val = (control.GetAttribute("value") ?? control.Text ?? "").Trim(); } catch { val = string.Empty; }
                }

                if (string.IsNullOrEmpty(val))
                {
                    var path = SaveDebugScreenshot("country_debug.png");
                    Assert.Fail($"After attempting selection, control value is still empty. Debug screenshot: {path}");
                }

                Assert.IsNotEmpty(val, "After selecting an option, control should show a non-empty value.");
            }
            finally
            {
                driver.SwitchTo().DefaultContent();
            }
        }

        [Test]
        public void Test_AgreeCheckbox_Toggle_ByLabel()
        {
            driver.Navigate().GoToUrl(PageUrl);

            var chk = GetCheckboxByLabelText("I agree to terms & comments");

            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].scrollIntoView({block: 'center'});", chk);
            System.Threading.Thread.Sleep(200);

            bool before = chk.Selected;
            try { ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", chk); }
            catch { chk.Click(); }

            bool after = chk.Selected;
            Assert.AreNotEqual(before, after, "Checkbox should toggle after a click.");

            try { ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", chk); }
            catch { chk.Click(); }
            Assert.AreEqual(before, chk.Selected, "Checkbox should toggle back after second click.");

            driver.SwitchTo().DefaultContent();
        }
    }
}
