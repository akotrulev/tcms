using Tcms.Http.Contract;

namespace Tcms.Server.Seeding;

/// <summary>
/// The prose the fixture is made of — suite names, case titles, steps (the Java <c>DemoContent</c>, string for string).
/// </summary>
/// <remarks>
/// Written as a tester of a retail storefront would write it: a screen full of placeholder text reads as correct whatever it
/// does. Lengths vary on purpose, one title long enough to wrap and one deliberately terse.
/// </remarks>
public static class DemoContent
{
    public const string Checkout = "Checkout";

    public const string SharedCardCondition = "A signed-in shopper with a saved card";

    /// <summary>The full project's suites; the tag rules resolve each suite's third arm.</summary>
    public static readonly IReadOnlyList<SuiteSpec> WebSuites =
    [
        new(Checkout, "Everything from the cart page to the order confirmation, card and wallet.", ["checkout"]),
        new("Catalogue & Search", "Browsing, faceted search, sorting and the product detail page.", ["search"]),
        new("Account", "Registration, sign-in, password reset, addresses and order history.", []),
        new("Smoke", "The twenty minutes that decide whether a build is worth testing further.", ["smoke"]),
    ];

    /// <summary>Two levels: <c>feature</c> is the one hierarchical dimension, and a flat list never exercises the path column.</summary>
    public static readonly IReadOnlyList<string> WebFeatures =
    [
        "Storefront",
        "Storefront/Cart",
        "Storefront/Checkout",
        "Storefront/Search",
        "Accounts",
        "Accounts/Sign-in",
        "Accounts/Profile",
        "Fulfilment",
    ];

    public static readonly IReadOnlyList<ConditionSpec> WebConditions =
    [
        new(SharedCardCondition, true,
        [
            "Sign in as a customer whose account has at least one saved payment card.",
            "Confirm the account has no incomplete order in progress.",
        ]),
        new("Catalogue seeded with the reference product set", true,
        [
            "Load the 240-product reference catalogue.",
            "Confirm search indexing has caught up — the admin page reports Idle.",
        ]),
        new("Leave no order behind", false, ["Cancel any order this test placed.", "Empty the cart."]),
    ];

    public static readonly IReadOnlyList<CaseSpec> WebCases =
    [
        new(Checkout,
            "A shopper pays with a saved card and reaches the confirmation page",
            "Prove the shortest paid path through checkout still works end to end.",
            Priority.CRITICAL, Priority.CRITICAL, AutomationStatus.AUTOMATED,
            "checkout.saved_card.happy_path",
            ["checkout", "smoke", "payments"],
            [
                new("Open the cart with one in-stock item", "SKU NW-1042", "The cart shows one line and a subtotal of 34.00."),
                new("Continue to checkout", null, "The delivery address step opens with the saved address selected."),
                new("Accept the saved address and continue", null, "The payment step opens with the saved card selected."),
                new("Place the order", null, "The confirmation page shows an order number and the card's last four digits."),
            ]),
        new(Checkout,
            "A declined card leaves the basket intact and says why",
            "A failed payment must not cost the shopper their basket — the single most expensive checkout defect we have shipped.",
            Priority.CRITICAL, Priority.HIGH, AutomationStatus.AUTOMATED,
            "checkout.decline.basket_preserved",
            ["checkout", "payments", "negative"],
            [
                new("Reach the payment step with two items in the basket", null, "The order summary lists both items."),
                new("Pay with the always-declined test card", "4000 0000 0000 0002",
                    "The page stays on the payment step and explains the card was declined."),
                new("Open the cart", null, "Both items are still there, at the same quantities."),
            ]),
        new(Checkout,
            "Applying an expired discount code is refused without clearing the basket",
            "Discount handling is the part of checkout customers complain about most.",
            Priority.HIGH, Priority.MEDIUM, AutomationStatus.TO_BE_AUTOMATED, null,
            ["checkout", "promotions"],
            [
                new("Enter the expired code at the cart", "SPRING24", "The cart says the code has expired."),
                new("Check the totals", null, "The subtotal is unchanged and no discount line appears."),
            ]),
        new("Catalogue & Search",
            "Search results honour the price filter and the sort together",
            "The filter and the sort are applied by different services; the bug is always in the handover.",
            Priority.HIGH, Priority.MEDIUM, AutomationStatus.AUTOMATED,
            "search.filter_and_sort",
            ["search", "regression"],
            [
                new("Search for a term with more than 50 matches", "jacket", "The results page reports the match count."),
                new("Filter to 20–60 and sort by price ascending", null, "Every result is within the range and the prices ascend."),
                new("Move to the second page", null, "The filter and sort are still applied."),
            ]),
        new("Catalogue & Search",
            "A product with no stock shows as unavailable rather than disappearing",
            "Removing the page loses the SEO ranking, which is why this is a test and not an implementation preference.",
            Priority.MEDIUM, Priority.LOW, AutomationStatus.MANUAL, null,
            ["search"],
            [
                new("Open a product whose stock is zero", "SKU NW-0007",
                    "The page loads and the buy button is replaced by a notify-me form."),
            ]),
        new("Account",
            "Password reset link works once and then does not",
            "Single-use is the whole security property of the link.",
            Priority.HIGH, Priority.CRITICAL, AutomationStatus.AUTOMATED,
            "account.reset.single_use",
            ["account", "security", "smoke"],
            [
                new("Request a reset for a known address", "shopper@example.test",
                    "The confirmation page appears and one mail is sent."),
                new("Open the link and set a new password", null, "The password is changed and the shopper is signed in."),
                new("Open the same link a second time", null, "The link is refused as already used."),
            ]),
        new("Account",
            "Sign-in refuses a wrong password without revealing whether the account exists",
            "The error copy must not distinguish the two cases.",
            Priority.MEDIUM, Priority.HIGH, AutomationStatus.AUTOMATED,
            "account.signin.no_enumeration",
            ["account", "security"],
            [
                new("Sign in with a real address and a wrong password", null, "The generic failure message appears."),
                new("Sign in with an address that has no account", null, "The same message appears, word for word."),
            ]),
        new("Account",
            "Order history paginates",
            "Thin on purpose — a case whose value is that it is short.",
            Priority.LOW, Priority.LOW, AutomationStatus.NOT_AUTOMATABLE, null,
            ["account"],
            [new("Open order history for an account with 30 orders", null, "Ten are listed and the pager offers three pages.")]),
        new("Smoke",
            "The home page renders and its primary navigation works",
            "The first thing to check and the first thing to break.",
            Priority.CRITICAL, Priority.HIGH, AutomationStatus.AUTOMATED,
            "smoke.home",
            ["smoke"],
            [
                new("Open the home page", null, "It renders inside two seconds with no console error."),
                new("Follow each primary navigation link", null, "Each lands on its section and none answers 404."),
            ]),
    ];

    /// <summary>The one Gherkin case, so both step formats are on the screens that render steps.</summary>
    public const string WebGherkinTitle = "Free delivery is applied above the threshold and removed below it";

    public static readonly IReadOnlyList<string> WebGherkinSteps =
    [
        "Given the free-delivery threshold is 50.00",
        "When the basket subtotal reaches 52.00",
        "Then the delivery line reads Free",
        "When an item is removed and the subtotal falls to 38.00",
        "Then the delivery line reads 4.99",
    ];

    /// <summary>The thinner project: two suites, four cases — navigable, and quick to read.</summary>
    public static readonly IReadOnlyList<SuiteSpec> MobileSuites =
    [
        new("Onboarding", "First launch, permissions and sign-in.", []),
        new("Offline", "What the app does with no network.", ["offline"]),
    ];

    public static readonly IReadOnlyList<CaseSpec> MobileCases =
    [
        new("Onboarding",
            "First launch asks for notification permission once",
            "Asking twice is a store review problem.",
            Priority.HIGH, Priority.MEDIUM, AutomationStatus.MANUAL, null,
            ["onboarding"],
            [
                new("Install and launch the app", null, "The permission prompt appears once."),
                new("Deny, then relaunch", null, "No prompt appears; the settings hint is shown instead."),
            ]),
        new("Onboarding",
            "Sign-in survives being backgrounded mid-flow",
            "iOS reclaims the web view; the token must not be lost with it.",
            Priority.MEDIUM, Priority.MEDIUM, AutomationStatus.TO_BE_AUTOMATED, null,
            ["onboarding", "regression"],
            [
                new("Start sign-in and background the app", null, "The app suspends."),
                new("Return to the app", null, "The sign-in flow resumes where it was."),
            ]),
        new("Offline",
            "The basket survives a flight-mode round trip",
            "The basket is the one thing that must be local.",
            Priority.CRITICAL, Priority.HIGH, AutomationStatus.AUTOMATED,
            "offline.basket.persist",
            ["offline", "smoke"],
            [
                new("Add two items, then enable flight mode", null, "An offline banner appears."),
                new("Force-quit and relaunch, still offline", null, "Both items are still in the basket."),
                new("Restore the network", null, "The banner clears and the basket syncs without duplicating."),
            ]),
        new("Offline",
            "A queued order is sent once when the network returns",
            "Duplicate orders are the expensive failure of any offline queue.",
            Priority.CRITICAL, Priority.CRITICAL, AutomationStatus.TO_BE_AUTOMATED, null,
            ["offline", "payments"],
            [
                new("Place an order while offline", null, "The app accepts it and marks it pending."),
                new("Restore the network and wait", null, "Exactly one order appears in history."),
            ]),
    ];

    /// <summary>The second company's domain, so the two are not confusable.</summary>
    public static readonly IReadOnlyList<SuiteSpec> EhrSuites =
    [
        new("Patient Record", "Creating, amending and merging patient records.", []),
        new("Access & Audit", "Who may read what, and the trail it leaves.", ["audit"]),
    ];

    public static readonly IReadOnlyList<CaseSpec> EhrCases =
    [
        new("Patient Record",
            "An amended record keeps its previous value in the history",
            "Regulated: an amendment that overwrites is a reportable event.",
            Priority.CRITICAL, Priority.CRITICAL, AutomationStatus.MANUAL, null,
            ["regulated"],
            [
                new("Open a record and amend the allergy list", null, "The amendment is saved."),
                new("Open the record's history", null, "The previous list is shown with who changed it and when."),
            ]),
        new("Access & Audit",
            "Reading a record outside your own caseload is permitted and logged",
            "Break-glass access is allowed; unlogged break-glass access is not.",
            Priority.CRITICAL, Priority.CRITICAL, AutomationStatus.MANUAL, null,
            ["audit", "regulated"],
            [
                new("Open a record belonging to another clinician's caseload", null, "The record opens after a reason is given."),
                new("Check the audit trail", null, "The read is recorded with the reason and the reader."),
            ]),
        new("Access & Audit",
            "A discharged patient's record becomes read-only after 30 days",
            "Short, and the one case here that is about time passing.",
            Priority.MEDIUM, Priority.MEDIUM, AutomationStatus.TO_BE_AUTOMATED, null,
            ["audit"],
            [new("Open a record discharged 31 days ago", null, "Every field is read-only and the reason is shown.")]),
    ];

    /// <summary>A case before it becomes a request — the fields the fixture varies.</summary>
    public sealed record CaseSpec(
        string Suite,
        string Title,
        string Objective,
        Priority Priority,
        Priority Severity,
        AutomationStatus Automation,
        string? AutomationKey,
        IReadOnlyList<string> Tags,
        IReadOnlyList<Step> Steps);

    public sealed record Step(string Action, string? TestData, string Expected);

    public sealed record SuiteSpec(string Name, string Description, IReadOnlyList<string> TagRules);

    public sealed record ConditionSpec(string Title, bool Precondition, IReadOnlyList<string> Body);
}
