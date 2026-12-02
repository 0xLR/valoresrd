# ValoresRD

ValoresRD is a C# calculator for bonds issued in the Dominican Republic. Originally built around 2018, it was designed to give trading firms an affordable alternative to subscribing to Bloomberg Terminal solely to compute valuations of securities in their portfolios. It calculates prices, yields, accrued interest, and payment cash flows for supported bond conventions.

The original application used ASP.NET Web API on .NET Framework 4.6.1, SQL Server, and a separately hosted PHP frontend. This restored edition is a standalone **Blazor WebAssembly** app: the C# calculator runs in the browser and reads a static JSON bond catalog. No valuation API or database is required. The redesigned Spanish-language interface keeps the original three calculation modes and complete results, with a responsive instrument panel, bond summary, valuation highlights, and exportable payment tables. A small JavaScript bridge calls the C# adapter directly. The original calculation engine remains unchanged for archival regression checks; newer BCRD records use a separate, reference-tested implementation described below.

## Original interface screenshots

These screenshots document the restored legacy interface before its visual redesign and newer catalog. The current interface and active data differ.

Select a Dominican bond, settlement date, nominal amount, and calculation input.

![Bond calculator with Banco Central selected and calculation by yield](docs/screenshots/bond-calculator.png)

Review the valuation, including clean and dirty prices, yield, and accrued interest.

![Valuation results for a historical Banco Central certificate](docs/screenshots/valuation-results.png)

Inspect the payment schedule and present value of each cash flow.

![Payment schedule showing coupon payments, principal repayment, and present values](docs/screenshots/payment-schedule.png)

## Run locally

Install the **.NET 10 SDK**, then run from the repository root:

```sh
dotnet run --project src/ValoresRD --urls http://localhost:8080
```

Open http://localhost:8080 and wait for the WebAssembly runtime and catalog to load. The local development server only serves files; all valuations run in your browser. Stop it with Ctrl+C. The first build restores the Microsoft Blazor packages.

On this Windows checkout, a project-local .NET 10 SDK is available in the ignored `artifacts/sdk/dotnet/` folder. If your system `dotnet` is still version 8, use this PowerShell helper instead:

```powershell
./tools/Start-Local.ps1
```

The helper uses that local SDK when present, otherwise the installed .NET 10 SDK. No database, credentials, PHP, or server-side .NET runtime is needed by visitors. A current browser with JavaScript and WebAssembly enabled is required.

### Validate locally

```powershell
./tools/Test-Smoke.ps1
# With the local preview running, also check its static resources:
./tools/Test-Smoke.ps1 -BaseUrl http://localhost:8080
```

The checks compare current calculations with 45 saved BCRD yield-to-price examples and five price-to-yield examples, then exercise all 221 eligible regular records in all three modes and in their final coupon period under English and Spanish cultures. Fourteen records with inconsistent terms, irregular dates, or unsupported principal repayments must be rejected. Archived checks still cover the 70 legacy bonds, their recorded output, and the unchanged `CalcBond.cs` fingerprint. These checks do not replace browser testing or verification of an issue's contractual terms. The application makes no live calculation API requests.

If Node.js 22 or later is installed, `node --test tests/frontend.test.cjs` checks UI state transitions, denomination steps, C# call parameters, error recovery, and CSV export using a small DOM test double. It does not verify visual layout or native browser behavior.

### Static publish and GitHub Pages deployment

```powershell
# Preview at a domain root:
./tools/Publish-Static.ps1
# Prepare for the GitHub project URL /valoresrd/:
./tools/Publish-Static.ps1 -BasePath /valoresrd/
```

The deployable files are in `artifacts/site/wwwroot/`. Serve this directory over HTTP rather than opening `index.html` as a local file. The script changes the **published** base URL and creates `.nojekyll`; it does not deploy, push, enable Pages, or change the source base URL. This app has no client-side routes requiring a Pages 404 workaround.

The repository has two branches: **`main`** contains source code, and **`gh-pages`** contains the generated static site. Edit `main`; do not edit `gh-pages` manually.

The [Pages workflow](.github/workflows/pages.yml) runs on pushes to `main` and can also be dispatched manually. It checks calculations and the UI controller, builds with the configured Pages base path, updates `gh-pages`, and deploys the same files through GitHub's official Pages action. In repository **Settings → Pages**, the publishing source remains **GitHub Actions**. The generated branch is the published-file history, while the action performs deployment; this requires no stored personal access token. The `github-pages` environment must allow deployments from `main`.

Publishing is deliberately untrimmed to retain the legacy engine's `DataTable` behavior and JSON serialization. This increases the initial download; AOT and trimming can be investigated separately after browser validation. The interface uses system fonts and local styles, with no external font or UI-library requests.

## Containers

With Docker running in Linux container mode:

```sh
docker compose up --build
```

Open http://localhost:8080. The container builds the WebAssembly app with .NET 10 and serves the published static files using unprivileged Nginx; there is no running C# backend. Alternatively, open this folder in VS Code with Dev Containers, choose **Reopen in Container**, and run the local command above. The dev container forwards port 8080. Docker execution has not been verified in this environment.

## Current catalog and methodology verification

The active file is [`newer_bonds.json`](src/ValoresRD/wwwroot/data/newer_bonds.json), normalized from the user-supplied export of the [BCRD calculator](https://www.bancentral.gov.do/a/titulos-valores-actual-actual-icma). It contains **235 records**, including corporate and sovereign instruments as well as Banco Central notes. The original API response is retained in [`data/bcrd-source.json`](data/bcrd-source.json). Regenerate the normalized file with `./tools/Import-NewerBonds.ps1` and reload the page.

| Source methodology | Records | Implementation |
| --- | ---: | --- |
| ICMA | 21 | Equal coupons, actual coupon-period fraction |
| Actual/Actual | 32 | Variable coupons and BCRD calendar denominator; Hacienda price rounding |
| Actual/365 | 140 | 365-day coupon denominator; separate BCRD accrual convention |
| Actual/360 | 16 | 360-day coupon denominator; separate BCRD accrual convention |
| ISMA-30-360 | 26 | Equal coupons, 30/360 accrual and discount fraction |

Source IDs, not ISINs, identify records: two pairs have repeated ISINs, including one pair with distinct mnemonic codes. All records are preserved, issuer capitalization is normalized, and duplicate-ISIN options include their source ID. The Título dropdown shows mnemonic, maturity date, and coupon rate. The default issuer is BCRD; the UI prefers an unexpired regular record and today's settlement date, clamped to the selected issue's valid date range.

**Missing terms are not inferred.** The original BCRD export has no currency, contractual denomination, amortization schedule, call schedule, or floating-rate reset terms. For records without supplemental terms, currency is displayed as unspecified (`u.m.`, monetary units), and the computational increment of 1 is not a claimed minimum investment. Calculations assume a constant stated coupon and full principal repayment at maturity. A regular date pattern does not establish that a real security is a bullet bond; verify the prospectus before using a valuation.

### Supplied Banco Central offering terms

[`data/bcrd-offering-terms.json`](data/bcrd-offering-terms.json) transcribes a 19-row table supplied by the user on **December 2, 2026**, following their SIMV directory reference. These rows are user-supplied evidence, not independently downloaded or verified SIMV records. The supplied ISINs, issue dates, maturity dates, and coupon rates all match the BCRD export. The importer applies terms only after those fields and the BCRD issuer match; conflicts or unmatched ISINs stop the import.

For these 19 notes, the catalog now records **DOP**, a **DOP 10,000 unit face value**, the fixed-rate description, emission name, total offering amount, audience, and a separately stored **DOP 1,000,000 offer minimum**. The UI displays these under **Datos de la oferta**. Nominal inputs use the unit face-value increment. The offer minimum is informational and is not imposed as a valuation floor: the calculator can value smaller existing positions. This does not assert a secondary-market minimum or permission to subscribe below the stated offer minimum.

[`data/issuer-currencies.json`](data/issuer-currencies.json) records the user's December 2, 2026 confirmation that CEPM, EGE ITABO, ENADOM, HAINA INVESTMENT, and REMIX are denominated in USD (16 catalog records). For Hacienda, names containing `MHUS` are USD (4 records); all other Hacienda names are DOP (27 records). The importer applies this name rule only to Hacienda, using the source mnemonic (`nemotecnicCode`, displayed as the bond name) and a case-insensitive substring match. This is user-supplied information, not independently verified issuer documentation. The user also confirmed DOP for all remaining catalog issuers except FID BONA CAPITAL, FID. LARIMAR, GlobalLink, RD VIAL, and TIDOM, whose currencies remain unspecified. This includes DOP for CONSORCIO MACAO and the two remaining BCRD records. The file explicitly lists confirmed issuers so newly imported issuers do not automatically inherit DOP. These currency mappings do not supply denominations or offer minimums. Subsequent document research supplements these user confirmations as described below.

The two remaining BCRD records and all other unmatched securities retain their unknown terms. Supplementation does not change pricing equations or supply a contractual amortization schedule, and it does not unblock the eleven previously withheld records. Regenerating the catalog preserves the supplemental information.

### Documented currencies and principal repayments

[`data/verified-bond-currencies.json`](data/verified-bond-currencies.json) records 25 individually matched ISINs, source URLs, and the December 2, 2026 research date. It supplements currencies only: Bona Capital (1), RD Vial (13), and TIDOM (3) are DOP; Larimar (2) is USD. Six GlobalLink records are sourced individually: `USP3579ECQ81`, `USP3579ECS48`, `USP3579ECV76`, and `USP3579ECY16` are DOP; `USP3579ECU93` and `USP3579ECZ80` are USD. The other 18 GlobalLink records retain unspecified currency. Totals are **193 DOP, 24 USD, and 18 unspecified**. Currency evidence does not establish denominations, offer minimums, or repayment schedules.

Larimar documents show principal redemptions before maturity; the [TIDOM prospectus, section 2.6](https://parval.com.do/wp-content/uploads/2024/07/SIVTIT-001-PD-1220.pdf#page=61) describes scheduled monthly Class A principal repayments and additional payment rules. All five catalog records for these two groups are withheld pending implementation and verification of their contractual schedules. The two Larimar records were already withheld for irregular dates; the three TIDOM records are newly withheld. There are **14 withheld records and 221 eligible records**. Pricing algorithms remain unchanged.

Seven records have non-regular issue/maturity dates: IDs **493, 597, 642, 643, 663, 724, and 725**. Four more (**662, 680, 681, 682**) have stated terms that conflict with otherwise regular dates, making eleven records with date or term issues. They remain selectable for reference but valuation is disabled until a contractual coupon schedule is supplied. In particular, BCRD's captured response for REMIX record 663 and PARVAL record 662 contain payments after maturity and negative final coupons. This anomalous output is retained in the fixtures as a counterexample, not reproduced as a valid pricing method.

Inputs must be strictly after issue and before maturity. Direct yield input is a percentage in `(0, 100]`; price input is a percentage and transaction value is an amount in the same unspecified monetary units as nominal. Unlike the public BCRD form, this app does not reject weekends or validate market holidays. Dates and amounts should be checked independently.

### Comparison evidence and limits

On November 30, 2026, synthetic requests were submitted to the calculation endpoint used by [the Bank's embedded calculator](https://www.bancentral.gov.do/a/titulos-valores-actual-actual-icma-iframe): `POST /Home/CalculateActualActual`. No live service is used by this app or by normal tests.

- [`bcrd-reference.json`](tests/fixtures/bcrd-reference.json) contains 48 complete responses: 45 supported examples, two irregular REMIX counterexamples, and one inconsistent-term PARVAL counterexample. Cases cover all five methodologies, monthly/quarterly/semiannual frequencies, odd coupon counts, leap day, year boundaries, month-end dates, two yields (10% and 7.25%), and two nominal amounts (100,000 and 123,456).
- [`bcrd-inverse-reference.json`](tests/fixtures/bcrd-inverse-reference.json) contains five official clean-price-to-yield results, one per methodology.
- Tests require clean-price agreement within **0.0000001 percentage point**, accrued interest within **0.00501 monetary unit**, transaction value within **0.01**, and grouped payment/PV rows within **0.011** to account for independently rounded coupon and principal rows. Coupon dates must match. Inverse yields must agree within **0.00001 percentage point**.
- `./tools/Refresh-BcrdReferences.ps1` explicitly refreshes the forward snapshots. Review changes rather than automatically accepting altered expectations.

This is reproducible agreement with selected public-calculator outputs, not independent certification of financial correctness, endorsement by BCRD, or verification of every security's terms. BCRD's own calculator provides its data for reference and disclaims responsibility for its accuracy and use. Duration is computed locally; the referenced BCRD response does not supply a duration to compare.

### Differences from the original engine

[`CatalogCalculator.cs`](src/ValoresRD/CatalogCalculator.cs) handles the new catalog separately. [`CalcBond.cs`](src/ValoresRD/CalcBond.cs) is unchanged, and the former catalog lives only in [`legacy-bonds.json`](tests/fixtures/legacy-bonds.json). The XML importer now regenerates that archived fixture rather than the live catalog.

| Area | Legacy behavior | Current catalog path |
| --- | --- | --- |
| ICMA schedules | Annual-base pairing can index past an odd coupon count | Explicit regular schedule, including 2½-year notes |
| Actual/360 | No complete branch | Coupon and accrual formulas tested against BCRD outputs |
| Actual/Actual | First-period exceptions and February boundary rules differ | BCRD-comparison calendar rule and explicit Hacienda rounding |
| Fixed-basis accrual | Same 365-day denominator for coupons and accrued interest | Distinguishes coupon basis from BCRD's leap-year accrual basis |
| ISMA-30-360 | Requires `FirstPayment`, not supplied by the former adapter | Builds verified regular schedules from issue and maturity |
| Yield inversion | Mismatched derivative and no reliable convergence status | Bracketed bisection with a residual check |
| Irregular dates | Attempts a heuristic schedule | Blocks valuation pending contractual dates |
| Duration | Historical non-standard formula | Present-value-weighted coupon-period time in years |

### Current catalog equations

Let $N$ be nominal, $c$ the decimal annual coupon, $y$ the decimal nominal annual yield, $m$ payments per year, $d_i$ actual days in coupon period $i$, and $a$ days since the previous coupon at settlement. Regular dates are generated from issue in $12/m$-month steps; maturity must align exactly. Coupons are $C_i$ and remaining flows are $F_i=C_i+N$ at maturity, otherwise $F_i=C_i$.

For the BCRD calendar denominator $B_i$, the implementation uses 366 when the payment is after February 28 in a leap year, or is on/before February 28 and its six-month lookback falls in a leap year; otherwise 365. This fixed six-month lookback is observed compatibility behavior, not a universal Actual/Actual definition.

| Method | Coupon amount | Accrued interest $A$ | Remaining coupon fraction $w$ |
| --- | --- | --- | --- |
| ICMA | $Nc/m$ | $Nc\,a/(m d_k)$ | $(d_k-a)/d_k$ |
| Actual/Actual | $Nc\,d_i/B_i$ | $Nc\,a/B_k$ | $(d_k-a)/d_k$ |
| Actual/365 | $Nc\,d_i/365$ | $Nc\,a/(365+\ell)$ | $(d_k-a)/d_k$ |
| Actual/360 | $Nc\,d_i/360$ | $Nc\,a/(360+\ell)$ | $(d_k-a)/d_k$ |
| ISMA-30-360 | $Nc/m$ | $Nc\,D_{360}/360$ | $1-D_{360}/(360/m)$ |

Here $\ell=1$ in a leap settlement year, except in the issue year when issue is after February 28; otherwise $\ell=0$. **The fixed-basis leap adjustment belongs to the observed BCRD accrual convention; it does not change the fixed coupon denominator.** $D_{360}$ uses the start day capped at 30, and caps an end day of 31 only when the adjusted start day is 30. It does not automatically change February's last day to 30.

With $n$ remaining coupons and $z=1+y/m$, pricing and duration are

$$
V(y)=\sum_{j=0}^{n-1}\frac{F_{k+j}}{z^{j+w}},\qquad
p_c=\frac{V-A}{N},\qquad p_d=\frac{V}{N}.
$$

$$
D_M=\frac{1}{V}\sum_{j=0}^{n-1}\frac{j+w}{m}\frac{F_{k+j}}{z^{j+w}}.
$$

For Hacienda Actual/Actual records, the clean-price ratio is rounded to six decimal places (four decimal places in percentage units), and the transaction amount is reconstructed from that price and unrounded accrued interest. Other methods retain calculation precision and round only the displayed amounts. BCRD lists principal separately; our payment table combines it with the last coupon. Hacienda's reported first discounted coupon is net of accrued interest; comparison tests reconcile that presentation before comparing rows.

To invert a clean price, solve $V(y)=Np_c+A$; to invert a transaction amount, solve $V(y)=V_{\text{input}}$. Bisection brackets the monotone positive-cash-flow function and rejects results that fail its residual tolerance. An inverse result may be negative even though direct yield input is restricted to positive values.

## Legacy calculation formulas

These equations describe the implementation in [`CalcBond.cs`](src/ValoresRD/CalcBond.cs), including its historical conventions and limitations. They are not a certification of market-standard valuation. GitHub renders the mathematical notation below.

### Notation and method selection

| Symbol | Meaning |
| --- | --- |
| $N$ | Nominal amount passed to the engine |
| $c$ | Annual coupon rate as a decimal, e.g. $0.0575$ |
| $y$ | Nominal annual yield as a decimal |
| $m$ | Coupon payments per year (`Periocidad`) |
| $t_0,t_1,\ldots,t_L$ | Issue date and scheduled payment dates |
| $s$ | Settlement date |
| $k$ | Index of the next payment; the previous date is $t_{k-1}$ |
| $n=L-k+1$ | Number of remaining payments |
| $d_i$ | Day count from $t_{i-1}$ to $t_i$ |
| $B_i$ | Annual day-count denominator for period $i$ |
| $a$ | Day count from $t_{k-1}$ to settlement |
| $C_i,R_i,F_i$ | Coupon, principal repayment, and total cash flow $F_i=C_i+R_i$ |
| $A$ | Accrued interest (`CuponCorrido`) |
| $V,Q$ | Transaction value (`ValorTransado`) and clean purchase amount (`ValorCompra`) |
| $p_c,p_d$ | Clean and dirty prices as ratios of nominal; multiply by 100 to display percentages |
| $\mathrm{round}_q(x)$ | .NET `Math.Round(x, q)`, using midpoint-to-even rounding |

The issuer's name does not select a unique formula: `CalculationMethod` does. The archived 70-bond catalog has 14 Banco Central bonds using method 1, 28 using method 2, seven using method 5, and 21 Hacienda bonds stored as method 3 and adapted to method 4. The retained MHUSD, HAINA, DOMINICANPOWER, and REMIX models are not entries in this catalog. Their methods and repayment terms must come from their issue records; they cannot be inferred from the issuer alone.

| Method | Engine convention | Coupon $C_i$ | Annual denominator $B_i$ |
| --- | --- | --- | --- |
| 1 | Banco Central Actual/Actual, paired periods | $Nc\,d_i/B_i$ | Sum of actual days in the paired coupon periods |
| 2 | Banco Central Actual/Actual, calendar rule | $Nc\,d_i/B_i$ | 365 or 366 under the legacy leap-year rule below |
| 3 | Historical Hacienda convention | Not independently implemented in this engine | Adapter maps to method 4 |
| 4 | Hacienda Actual/Actual | $Nc\,d_i/B_i$ | 365 or 366 under the Hacienda rule below |
| 5 | Banco Central ICMA branch | $Nc/m$ | Paired-period denominator, although coupons and accrual use $m$ directly |
| 6 | Actual/365 branch | $Nc\,d_i/365$ | 365 |
| 7 | USD 30/360 branch | $Nc\,d_i/360$ | 360 |
| 8 | Special Hacienda branch | Same as method 4 | Same as method 4, plus a final-payment discount adjustment |
| 9 | Additional legacy Actual/Actual branch | $Nc\,d_i/B_i$ | 366 if payment year is leap and payment is after February 28; otherwise 365 |

Method 9 exists in the engine but is absent from the `CalculationMethods` enum. The UI's `Bono`, `Nota`, and `Certificado` labels are instrument descriptions; they do not introduce separate pricing equations.

### Dates, day counts, and accrued interest

For methods other than 7, the engine derives the number of payments from whole months between issue and maturity, divided by $12/m$. It generates dates forward from issue in $12/m$-month increments and substitutes maturity for the final date. Method 7 instead generates dates from the explicit `FirstPayment`, then appends maturity. These rules do not constitute general support for irregular coupon schedules.

Methods other than 7 use actual calendar days for $d_i$ and $a$. Method 7 uses the following implemented 30/360 function:

$$
D_{360}(u,v)=360(Y_v-Y_u)+30(M_v-M_u)+(D'_v-D'_u).
$$

Here $D'_u=30$ if the start date is the 31st or the last day of February; otherwise it is the original start day. The end day becomes 30 only if the adjusted start day is 30 and the original end day is 31. Other end days are unchanged. This is the code's specific rule, not a claim that all 30/360 variants are interchangeable.

For methods 1 and 5, periods are paired from issue:

$$
B_{2j-1}=B_{2j}=d_{2j-1}+d_{2j}.
$$

This implementation assumes complete pairs and is principally suited to the semiannual schedules for which it was written.

For methods 2, 4, and 8, define $H_i$ as February 28 in the payment year, and the predicate

$$
E_i=\bigl[\mathrm{leap}(\mathrm{year}(t_i))\land t_i>H_i\bigr]
\lor\bigl[\mathrm{leap}(\mathrm{year}(t_i-6\text{ months}))\land t_i<H_i\bigr].
$$

Method 2 sets $B_i=366$ when $E_i$ is true and $i>1$; otherwise $B_i=365$. Methods 4 and 8 use February 28 of the **issue year** for $H_1$, and the payment-year date for subsequent periods. They set $B_i=366$ when $E_i$ is true, except that the first period uses 365 if issue is after $H_1$; otherwise they use 365. The fixed six-month lookback and these exceptions are historical code behavior, not a general Actual/Actual definition.

The remaining fraction of the current coupon period and the periodic discount base are

$$
\alpha=\frac{d_k-a}{d_k},\qquad z=1+\frac{y}{m}.
$$

Accrued interest is rounded to cents before pricing:

$$
A=\begin{cases}
\mathrm{round}_2\!\left(\dfrac{Nc\,a}{m\,d_k}\right),&\text{method 5},\\
\mathrm{round}_2\!\left(\dfrac{Nc\,a}{B_k}\right),&\text{other methods}.
\end{cases}
$$

### Price from yield

For methods 1, 2, 5, 6, 7, and 9, the engine discounts remaining cash flows in coupon-period units:

$$
V(y)=\sum_{j=0}^{n-1}\frac{F_{k+j}}{z^{j+\alpha}},\qquad Q=V-A.
$$

For method 4, the first discounted flow has accrued interest subtracted, so the summed present value is a **clean amount**:

$$
S_4(y)=\sum_{j=0}^{n-1}\frac{F_{k+j}}{z^{j+\alpha}}-A,
\qquad
V=N\mathrm{round}_6\!\left(\frac{S_4(y)}{N}\right)+A.
$$

Method 8 uses the same clean-amount treatment, but adds a hard-coded $1/184$ of a coupon period to the final flow's exponent:

$$
S_8(y)=\sum_{j=0}^{n-1}\frac{F_{k+j}}{z^{e_j}}-A,
\qquad
e_j=j+\alpha+\frac{\mathbf{1}_{\{j=n-1,\ j\ge1\}}}{184}.
$$

The $j\ge1$ condition reflects the actual control flow: with just one remaining payment, the first-payment branch takes precedence and the extra offset is not applied. Method 8 uses the same transaction-value rounding as method 4. The offset is a preserved special case whose contractual justification has not been verified.

Prices are then

$$
p_c=\mathrm{round}_q\!\left(\frac{V-A}{N}\right),\qquad
p_d=\mathrm{round}_q\!\left(\frac{V}{N}\right).
$$

Use $q=6$ for methods 4 and 8, and $q=10$ for all other methods.

Six decimal places in a **price ratio** correspond to four decimal places in the displayed percentage price.

For calculation by yield, the adapter also preserves `SetBCPrecioLimpio`: it recalculates a shallow clone with $N=10^9$ and copies back only $p_c$. Despite its name, the original call applies to every method. Because accrued interest is rounded to cents, this normalization can make the returned clean price differ slightly from $(V-A)/N$ at the user's nominal amount.

### Yield from clean price or transaction value

For input clean-price ratio $p_c$, the engine first sets

$$
V=Np_c+A,\qquad Q=V-A.
$$

For an input transaction amount $V$, it derives clean and dirty prices using the rounding rules above. It then seeks a root in $z=1+y/m$:

$$
f(z)=\begin{cases}
S_4(z)-Q,&\text{method 4},\\
S_8(z)-Q,&\text{method 8},\\
\displaystyle\sum_{j=0}^{n-1}F_{k+j}z^{-(j+\alpha)}-V,&\text{other methods}.
\end{cases}
$$

The iteration has the Newton–Raphson form

$$
z_{r+1}=z_r-\frac{f(z_r)}{D_{\mathrm{legacy}}(z_r)},\qquad y=m(z-1),
$$

but its implemented derivative is

$$
D_{\mathrm{legacy}}(z)=
-\sum_{j=0}^{n-1}(j+\alpha)F_{k+j}z^{-(j+\alpha+1)}
-N(n-1+\alpha)z^{-(n+\alpha)}.
$$

The final term is extra: principal is already present in the payment array. The derivative also omits method 8's exponent adjustment. These are known inconsistencies, not recommended numerical formulas. The usual initial estimate is $z_0=1+c/(mp_c)$; a special single-payment, negative-total-return case uses a 365-day estimate and a hard-coded divisor of 2 instead.

The loop stops after at most 1,000 iterations, on a `NaN` next estimate, or when the target equals the present value rounded to 12 decimal places. For methods 4 and 8, its stopping target is $V$ with multiple payments and $V-A$ with one payment, even though the root equation uses the clean amount $Q$. There is no reliable residual-tolerance or convergence-status check. Round-trip tests demonstrate internal consistency for tested inputs, not independent accuracy.

### USD and corporate amortizing bonds

For a bullet bond, the engine uses $R_L=N$ and $R_i=0$ before maturity. For an amortizing bond with $r$ principal repayments, it instead adds $N/r$ at zero-based array indices

$$
\ell_p=L-pm+1,\qquad p=r,r-1,\ldots,1.
$$

This index rule is not a general repayment schedule: it aligns annual installments with the last coupon of each year for semiannual payments, but not for arbitrary frequencies. Coupons still use the original $N$, without reducing it after repayments. The retained MHUSD, HAINA, DOMINICANPOWER, and REMIX paths share this behavior when their `Amortized` flag is enabled.

For comparison, a bond whose terms specify interest on outstanding principal would require the contractual schedule

$$
O_i=O_{i-1}-R_i,\qquad
C_i=O_{i-1}c\,\delta_i,\qquad F_i=C_i+R_i,
$$

where $O_{i-1}$ is principal outstanding before payment $i$ and $\delta_i$ is the contractual accrual fraction. This is a **description of the required correction**, not the current implementation. Settlement price must also be interpreted on the correct original-principal or outstanding-principal basis. In particular, the historical Haina 5.75% May 27, 2020 case should not be considered validated by the restored catalog's tests.

### Displayed duration

The field named `MacaulayDuration` also preserves a legacy formula. With $T$ the day count from settlement to maturity, define $h_j=d_{k+j}/B_{k+j}$ and $b_j=T/d_{k+j}$. The code computes

$$
D_{\mathrm{legacy}}=\frac{1}{V}\sum_{j=0}^{n-1}
\frac{\left[N(y/m)h_j+F_{k+j}\right]b_j}
{(1+yh_j)^{b_j+j}}.
$$

This is not the standard present-value-weighted time-to-payment definition of Macaulay duration, and its displayed value should not be treated as a verified duration in years. It does not feed back into price or yield calculations.

## Layout

```text
src/ValoresRD/           Blazor WebAssembly bootstrap, C# adapter, original engine and models
src/ValoresRD/wwwroot/   Original static frontend and WebAssembly startup
src/ValoresRD/wwwroot/data/ Active normalized BCRD catalog
data/                   Original supplied BCRD export
tests/fixtures/         Official reference snapshots and archived legacy catalog
tests/ValoresRD.Checks/  C# integration and regression checks
tools/                  Local preview, static publish, XML import, and checks
.devcontainer/          Linux development environment
```
