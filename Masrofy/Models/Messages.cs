using System.Globalization;

namespace Masrofy.Models;

public static class Messages
{
    private static readonly Dictionary<string, (string Ar, string En)> M = new()
    {
        // auth / account
        ["err.reauth"] = ("سجّل دخول تاني", "Please sign in again"),
        ["err.usernameFormat"] = ("اسم المستخدم من ٣ لـ ٣٠ حرف إنجليزي أو أرقام أو . _ -", "Username must be 3–30 characters: letters, numbers or . _ -"),
        ["err.passwordLength"] = ("كلمة المرور لازم تكون ٨ حروف على الأقل", "Password must be at least 8 characters"),
        ["err.passwordLengthNew"] = ("كلمة المرور الجديدة لازم تكون ٨ حروف على الأقل", "New password must be at least 8 characters"),
        ["err.usernameTaken"] = ("اسم المستخدم مستخدم قبل كده", "That username is already taken"),
        ["err.badCredentials"] = ("اسم المستخدم أو كلمة المرور غلط", "Incorrect username or password"),
        ["err.currentPasswordWrong"] = ("كلمة المرور الحالية غلط", "Current password is incorrect"),
        ["err.familyExists"] = ("انت أصلاً في عائلة، اخرج منها الأول", "You're already in a family — leave it first"),
        ["err.familyName"] = ("اسم العائلة غير صالح", "Invalid family name"),
        ["err.familyCode"] = ("كود العائلة غير صالح", "Invalid family code"),
        ["err.familyNotFound"] = ("الكود غلط أو العائلة مش موجودة", "Wrong code or the family doesn't exist"),
        ["err.notInFamily"] = ("انت مش في عائلة", "You're not in a family"),
        ["err.familyCodeGen"] = ("مقدرناش نعمل كود عائلة جديد، جرّب تاني", "Couldn't create a family code, try again"),
        ["err.registrationClosed"] = ("التسجيل مقفول حاليًا", "Registration is currently closed"),
        ["err.passwordExternal"] = ("حساب Google ما عندوش كلمة مرور", "Google accounts don't have a password"),
        ["err.googleNoEmail"] = ("حساب Google ما بعتش إيميل", "Your Google account didn't provide an email"),
        ["err.googleNotConfigured"] = ("تسجيل الدخول بـ Google مش مفعّل", "Google sign-in is not configured"),
        ["err.googleAuth"] = ("فشل تسجيل الدخول بحساب Google، جرّب تاني", "Google sign-in failed, try again"),
        ["err.emailInvalid"] = ("الإيميل غير صالح", "Invalid email address"),
        ["err.emailTaken"] = ("الإيميل ده مستخدم", "That email is already in use"),
        ["err.emailMissing"] = ("الحساب ده ما عندوش إيميل", "This account has no email"),
        ["err.emailNotVerified"] = ("لازم تأكّد إيميلك الأول", "Please verify your email first"),
        ["err.emailSendFailed"] = ("مقدرناش نرسل الإيميل، جرّب تاني", "Couldn't send the email, try again"),
        ["err.resetInvalid"] = ("رابط الاستعادة غير صالح أو انتهت صلاحيته", "This reset link is invalid or expired"),
        ["err.verifyInvalid"] = ("رابط التأكيد غير صالح أو انتهت صلاحيته", "This verification link is invalid or expired"),
        ["err.twofaInvalidCode"] = ("كود التحقق غلط", "Incorrect verification code"),
        ["err.twofaNotEnabled"] = ("التحقق بخطوتين مش مفعّل", "Two-factor authentication is not enabled"),
        ["err.twofaAlreadyEnabled"] = ("التحقق بخطوتين مفعّل أصلًا", "Two-factor authentication is already enabled"),
        ["err.twofaSetupRequired"] = ("ابدأ التفعيل الأول", "Start the setup first"),
        // gmail
        ["err.gmailNotConfigured"] = ("Gmail غير مهيأ", "Gmail is not configured"),
        ["err.gmailInvalidState"] = ("طلب غير صالح، جرّب تاني", "Invalid request, try again"),
        ["err.gmailTokenExchangeFailed"] = ("فشل استبدال الكود، جرّب تاني", "Failed to exchange code, try again"),
        ["err.gmailFetchEmailFailed"] = ("مقدرناش نجيب الإيميل من Google", "Could not fetch email from Google"),
        ["err.gmailNoEmail"] = ("الحساب ما عندهوش إيميل", "Account has no email"),
        ["err.gmailEmailTaken"] = ("الإيميل ده مرتبط بحساب تاني", "This email is linked to another account"),
        ["err.gmailNotConnected"] = ("حساب Gmail مش مرتبط", "Gmail account not connected"),
        ["err.gmailNeedsReconnect"] = ("الحساب محتاج إعادة ربط", "Account needs reconnection"),
        ["err.gmailMissingRefreshToken"] = ("مفيش توكن تحديث، اربط الحساب تاني", "Missing refresh token, reconnect account"),
        ["err.gmailRefreshFailed"] = ("فشل تحديث التوكن، جرّب تاني", "Failed to refresh token, try again"),
        ["err.gmailRateLimited"] = ("كتير طلبات، استنّي شوية", "Too many requests, wait a bit"),
        ["err.gmailSendFailed"] = ("فشل إرسال الإيميل، جرّب تاني", "Failed to send email, try again"),
        ["err.gmailUserDenied"] = ("تم رفض الإذن", "Permission denied"),
        // budget
        ["err.invalidIncome"] = ("الدخل غير صالح", "Invalid income"),
        ["err.invalidSavePct"] = ("نسبة التوفير لازم بين ٠ و ١٠٠", "Save percent must be between 0 and 100"),
        ["err.invalidCurrency"] = ("اسم العملة غير صالح", "Invalid currency"),
        ["err.expenseNotFound"] = ("المصروف غير موجود", "Expense not found"),
        ["err.invalidFixedName"] = ("اسم الالتزام غير صالح", "Invalid commitment name"),
        ["err.invalidDay"] = ("يوم الاستحقاق غير صالح", "Invalid due day"),
        ["err.notFound"] = ("غير موجود", "Not found"),
        ["err.tooManyCats"] = ("عدد التصنيفات كتير", "Too many categories"),
        ["err.invalidCat"] = ("نوع المصروف غير صالح", "Invalid expense category"),
        ["err.invalidLimit"] = ("حد التصنيف غير صالح", "Invalid category limit"),
        ["err.dupCat"] = ("تصنيف مكرر", "Duplicate category"),
        ["err.noteTooLong"] = ("الملاحظة طويلة", "Note is too long"),
        ["err.invalidAmount"] = ("المبلغ غير صالح", "Invalid amount"),
        ["err.invalidMonth"] = ("الشهر غير صالح", "Invalid month"),
        // misc
        ["err.badRequest"] = ("الطلب غير صالح، جرّب تاني", "Invalid request, please try again"),
        ["err.unexpected"] = ("حصل خطأ غير متوقع", "Something went wrong"),
        ["err.badOrigin"] = ("طلب من مصدر غير موثوق", "Request from an untrusted origin"),
    };

    public static string Resolve(string key, string lang, params object[] args)
    {
        if (!M.TryGetValue(key, out var v)) return key;
        var s = lang == "en" ? v.En : v.Ar;
        return args.Length == 0 ? s : string.Format(CultureInfo.InvariantCulture, s, args);
    }

    public static string RequestLang(HttpContext ctx)
    {
        var cookie = ctx.Request.Cookies["masrofy.lang"];
        if (cookie is "ar" or "en") return cookie;
        var al = ctx.Request.Headers.AcceptLanguage.ToString();
        return al.Contains("en", StringComparison.OrdinalIgnoreCase) ? "en" : "ar";
    }
}
