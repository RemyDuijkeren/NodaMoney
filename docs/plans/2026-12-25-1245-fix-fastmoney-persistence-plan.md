---
title: FastMoney Persistence - Plan
type: fix
date: 2026-12-25
topic: fastmoney-persistence
artifact_contract: ce-unified-plan/v1
product_contract_source: ce-brainstorm
execution: code
---

# FastMoney Persistence - Plan

## Goal Capsule

- **Objective:** A FastMoney value that is stored or sent comes back with the same amount and currency when read as FastMoney, and the stored form also reads as Money under Money's normal rounding.
- **Means:** FastMoney uses Money's existing formats for System.Text.Json, the type-converter route, XML serialization and the ISerializable route, always with 4 decimals, and gets a short fixed display string. It gets no presentation API of its own.
- **Product authority:** The library maintainer. Decisions below were settled in session on 2026-12-25 and 2026-12-27.
- **Stop conditions:** Stop and ask when an existing Money serialization test has to change to pass, or when the build needs a new package.
- **Open blockers:** None.

---

## Product Contract

### Summary

FastMoney reads and writes the same JSON, type-converter and XML formats as Money (`EUR 10.2500`), always with its 4 decimals, so stored values round-trip as FastMoney and also read as Money, with Money's normal rounding. Its display text becomes that same fixed, culture-independent string. Culture-aware formatting, format strings and parsing stay with Money only.

### Problem Frame

FastMoney is the performance alternative to Money, and it ends up in DTOs, entities and API payloads. It has no serialization support of its own, so serializers fall back to its public properties, with these effects (measured with System.Text.Json on net10.0):

- Writing emits the amount, the currency code and the whole MoneyContext as a nested object.
- Reading that output back throws, because a MoneyContext cannot be deserialized.
- Reading Money's legacy object shape (`{"Amount":10.25,"Currency":"EUR"}`) as FastMoney succeeds and returns `0.0000 EUR`. The amount is read-only, so the serializer skips it without an error.
- XmlSerializer and DataContractSerializer both throw on FastMoney, because they try to serialize the MoneyContext (measured on net10.0).

The last case is silent data loss in a money library. Display text has a smaller problem: it is the compiler-generated record dump, including the full context, so logs and debugger views are noisy.

The README tells users to convert FastMoney to Money for presentation and formatting. Nothing in the library enforces that, and persistence was never addressed.

### Key Decisions

- **Persist yes, present no.** (session-settled: user-directed; chosen over refusing serialization with an error that points to Money, and over full formatting and parsing on FastMoney: FastMoney ends up in persisted models, so refusing only moves the bug to every user, while formatting stays Money's job.) Governs R1, R2, R3, R6, R7.
- **Reading follows the constructor.** (session-settled: user-approved; chosen over rejecting excess decimals: a read value behaves the same as a FastMoney created in code.) Governs R4, R5.
- **String form only.** (session-settled: user-directed; chosen over also reading Money's legacy object form: that form belongs to old Money data, and FastMoney never had a working JSON round trip to stay compatible with.) Governs R2.
- **XML and ISerializable are included.** (session-settled: user-directed 2026-12-28; chosen over leaving them out: Money supports both, both throw on FastMoney today, and DataContractSerializer, which is alive in modern .NET, needs a supported route. DataContractSerializer prefers the XML route over ISerializable, so the ISerializable route serves BinaryFormatter on the older .NET versions.) Governs R10, R11.
- **Always 4 decimals.** (session-settled: user-directed 2026-12-28; chosen over writing the amount with whatever scale it happens to have: FastMoney's scale is always 4, so the written text is deterministic, for example `EUR 10.0000` and `EUR 0.0000`.) Governs R1, R7, R10, R11.

### Requirements

**Wire format**

- R1. Serializing a FastMoney with System.Text.Json produces Money's string format for the same amount and currency, always with exactly 4 decimals, for example `"EUR 10.2500"`, and reading it back as FastMoney gives the same value. Reading it as Money applies Money's normal rounding under the reader's current context, the same as converting in code: FastMoney 10.1234 EUR reads as Money 10.12 EUR under the default context, and a Money JSON converter given a no-rounding context keeps all 4 decimals. (Revised 2026-12-27, user-approved: "exactly the string Money produces" cannot hold. Revised 2026-12-28, user-directed: always 4 decimals.)
- R2. Deserializing as FastMoney accepts the string form in either order (`"EUR 10.25"`, `"10.25 EUR"`). The legacy object form with `Amount` and `Currency` belongs to old Money serialization and is not accepted: it fails with a serialization error instead of reading as zero.
- R3. The type-converter route that Newtonsoft.Json and other TypeDescriptor-based tools use converts FastMoney to and from the same string form as R1 and R2, with no new package dependency.

**Reading rules**

- R4. A read amount with more than 4 decimals rounds to 4 decimals exactly as the FastMoney constructor does with its default context, not the caller's current thread context.
- R5. A read amount outside FastMoney's range fails with a serialization error that names the allowed range. It is never clamped or silently rounded into range.
- R6. Invalid input and JSON null fail the same way they fail for Money. A nullable FastMoney field reads JSON null as no value.

**Display and boundaries**

- R7. FastMoney's display text is the R1 wire string, independent of the current culture. It no longer shows the record dump or the context.
- R8. FastMoney gains no format strings, culture-aware formatting or text parsing API. Callers convert to Money for those, as the README states.
**XML and ISerializable**

- R10. XmlSerializer reads and writes FastMoney in Money's current XML shape, an element with a `Currency` attribute and the amount as content, for example `<Price Currency="EUR">10.2500</Price>`. Money's legacy attribute-only shape (`Amount` and `Currency` attributes) is not accepted, consistent with the string-form-only decision for JSON. Reading follows R4 and R5.
- R11. Binary serialization is supported on the older .NET versions where Money supports it (BinaryFormatter, removed from .NET 9 and disabled by default from .NET 8). It goes through the ISerializable route. DataContractSerializer uses the XML route (R10), not this one. The ISerializable route stores the amount and currency code under the same names Money uses (`Amount`, `Currency`), with the amount at 4 decimals. Reading follows R4 and R5.

**Docs**

- R9. The README FastMoney section and the CHANGELOG Unreleased section describe the new behavior. The display-text change is listed under Changed and the silent zero read under Fixed.

### Acceptance Examples

- AE1. **Covers R1, R2.** Given a FastMoney of 10.25 EUR, when it is serialized and read back as FastMoney, then the result is 10.25 EUR. When the same JSON is read as Money, the result is also 10.25 EUR.
- AE2. **Covers R2.** Given the JSON `{"Amount":10.25,"Currency":"EUR"}`, when it is read as FastMoney, then reading fails with a serialization error and never returns 0 EUR.
- AE3. **Covers R4.** Given the JSON `"EUR 1.23455"`, when it is read as FastMoney, then the result is 1.2346 EUR (banker's rounding to 4 decimals). This holds even when the caller's current MoneyContext uses a different rounding mode.
- AE4. **Covers R5.** Given an amount above FastMoney's maximum of 922,337,203,685,477.5807, when it is read as FastMoney, then reading fails with a serialization error that names the range.
- AE5. **Covers R6.** Given JSON null, when it is read into a non-nullable FastMoney field, then reading fails as it does for Money. When it is read into a nullable FastMoney field, the field has no value.
- AE6. **Covers R7.** Given a FastMoney of 10.25 EUR on a thread whose culture uses a comma decimal separator, when its display text is requested, then it is `EUR 10.2500`.
- AE7. **Covers R1.** Given a FastMoney of 10.1234 EUR, when it is serialized and read back as FastMoney, then the result is 10.1234 EUR. When the same JSON is read as Money under the default context, the result is 10.12 EUR. When it is read through a Money JSON converter given a no-rounding context, the result is 10.1234 EUR.
- AE8. **Covers R1, R10, R11.** Given FastMoney values of 10 EUR and 0 EUR, when they are written by any of the four routes, then the amounts are written as `10.0000` and `0.0000`.
- AE9. **Covers R10.** Given a DTO with a FastMoney property of 10.25 EUR, when it is serialized with XmlSerializer and read back, then the property is 10.25 EUR; the same XML read into a DTO with a Money property gives 10.25 EUR.
- AE10. **Covers R10.** Given a FastMoney of 10.25 EUR, when it is written and read with DataContractSerializer, then the result is 10.25 EUR.

### Scope Boundaries

- Money's legacy JSON object form and legacy XML attribute shape are not read as FastMoney (see Key Decisions).
- No culture-aware formatting, format strings or parsing on FastMoney (per R8).
- No change to Money's wire format or to the observable behavior of Money's converters.
- No configurable converter variant for FastMoney, such as one that takes a caller-supplied context. Add it when someone asks.

### Dependencies / Assumptions

- Money and FastMoney share one parser for the string form, so the two types cannot drift apart on what they accept.
- Nobody depends on FastMoney's current serialized shape: it cannot be read back, and it is undocumented and unsupported. (session-settled: user-directed; chosen over a CHANGELOG Changed entry for clients that only read the old object output: the old behavior was never supported.)

### Sources / Research

- `src/NodaMoney/Serialization/MoneyJsonConverter.cs:36-111`: Money's JSON read forms, the string parse in either order, and the write format.
- `src/NodaMoney/Serialization/MoneyTypeConverter.cs:24-70`: Money's string conversion for TypeDescriptor and Newtonsoft, a second copy of the same parse with different exception types.
- `src/NodaMoney/Money.Serializable.cs`: the attributes that attach Money's converters (lines 14-16), the ISerializable keys, and the current and legacy XML shapes.
- `src/NodaMoney/FastMoney.cs:71-104`: the FastMoney constructor's default context, rounding to 4 decimals and range error.
- `src/NodaMoney/FastMoney.Convertible.cs:12-14`: the explicit conversions between Money and FastMoney. Converting to Money rounds to the current context.
- `README.md:302-303`: "For presentation and formatting, convert `FastMoney` type to `Money`."
- `tests/NodaMoney.Tests/Serialization/`: existing Money serialization specs and the V2 JSON test data to reuse.

---

## Planning Contract

### Key Technical Decisions

- KTD1. **Write from FastMoney's own amount, never through a conversion to Money.** The conversion rounds to the caller's current context (`src/NodaMoney/FastMoney.Convertible.cs:12-14`), so 1.2346 EUR would be written as 1.23 under the default context. Every route writes the currency code and the amount with the invariant culture and exactly 4 decimals. FastMoney's amount property does not give a stable scale (the probe shows 10 EUR as `10` and 0 EUR as `0.0000`), so the writer forces 4 decimals, by format or by building a decimal with scale 4 from the stored ticks. Governs R1, R3, R7, R10, R11.
- KTD2. **Read by parsing the amount and currency, then calling the FastMoney constructor with no context.** That constructor picks FastMoney's own default context (scale 4, banker's rounding), which gives R4 by construction, independent of the thread context. It replaces the earlier idea of reading through Money's reader with a FastMoney context: that reader also accepts the object form R2 now rejects, and building a Money first adds a second rounding step and a second range check whose exception would need its own mapping. Governs R2, R4, R5.
- KTD3. **One shared internal parser for the string form, used by all four converters.** Money's JSON converter and type converter each hold a copy of the "currency then amount, or amount then currency" parse (`src/NodaMoney/Serialization/MoneyJsonConverter.cs:56-111`, `src/NodaMoney/Serialization/MoneyTypeConverter.cs:24-70`). Extract that part into one internal static helper in `src/NodaMoney/Serialization/` that reports whether it found a decimal amount and a currency code, in either order. Each caller keeps its own checks, exception types and messages: Money's type converter still throws its format error for a missing space and its serialization error otherwise, and Money's JSON converter still throws its JSON error. Resolving the currency code and constructing the value stay in each caller. Governs R2, R3, R6. (session-settled: user-approved; chosen over a third and fourth copy of the parse: one parser keeps Money and FastMoney accepting the same strings.)
- KTD4. **FastMoney's JSON converter accepts only a string token.** Null throws a JSON error modeled on Money's null message, naming FastMoney and pointing to the nullable type. An object or any other token throws the FastMoney invalid-format JSON error. System.Text.Json handles the nullable FastMoney field itself, as it does for Money. Governs R2, R6.
- KTD5. **The range error is caught by its own type before the general argument-error catch.** The constructor throws an argument-out-of-range error whose message does not name the range. The JSON converter rethrows it as a JSON error stating -922,337,203,685,477.5808 to 922,337,203,685,477.5807, and the type converter rethrows it as its serialization error with the same text. The original error is kept as the inner exception. Governs R5.
- KTD6. **Both new converter types are public, in the `NodaMoney.Serialization` namespace, unsealed like Money's.** Consumer projects that use the System.Text.Json source generator instantiate the converter named in the attribute directly, which needs a public type with a public parameterless constructor. Governs R1, R3.
- KTD8. **XML and ISerializable mirror Money's implementation on the FastMoney serializable partial.** Write Money's current XML shape, read only that shape, and read through the FastMoney constructor (KTD2) with the range error mapped as in KTD5. Assigning the read value inside the XML read method uses the same in-place assignment Money uses for its readonly struct. The ISerializable constructor is private, like Money's, and FastMoney is marked serializable as Money is, which BinaryFormatter requires on top of the ISerializable implementation. Governs R10, R11.
- KTD7. **Attributes go on a new `src/NodaMoney/FastMoney.Serializable.cs` partial, the display override in `src/NodaMoney/FastMoney.cs`.** This follows the partial-by-concern layout. The display text is not formatting (R8), so it does not get a `.Formattable` partial. Overriding the display method in a record struct stops the compiler from generating the record dump. Governs R7.

### Technical Design

```
write:  FastMoney --> "<code> <amount, invariant>"                       (KTD1)
read:   string token --> shared parser --> code + decimal
                     --> currency lookup --> FastMoney ctor, default context  (KTD2, KTD3)
        null / object / other token --> JSON error                        (KTD4)
        ctor range error --> JSON or serialization error naming the range  (KTD5)
XML:    <X Currency="EUR">10.2500</X>  and  ISerializable: Amount + Currency   (KTD8)
```

Probe results on net10.0: FastMoney 10.00 EUR has an amount text of `10`, FastMoney 0 EUR has `0.0000`, and 1.23455 rounds to 1.2346. KTD1 therefore forces 4 decimals on write.

### Assumptions

- Newtonsoft.Json treats a struct whose type converter converts to and from string as a JSON string, as it already does for Money. The existing Newtonsoft spec for Money relies on the same behavior.
- The default FastMoney value has the no-currency code `XXX` and reads back through the currency lookup. U2 confirms it with a test.

### Sequencing

U1 first, because U2 and U3 call the shared parser. U2, U3, U4 and U6 are independent of each other; U2 and U6 both add to the FastMoney serializable partial. U5 last.

---

## Implementation Units

- U1. **Shared string parser, adopted by Money's converters.**
  - Files: new internal helper file in `src/NodaMoney/Serialization/`; `src/NodaMoney/Serialization/MoneyJsonConverter.cs`; `src/NodaMoney/Serialization/MoneyTypeConverter.cs`.
  - Work: extract the either-order parse (KTD3), keeping the netstandard2.0 fallbacks the current code has. Money's two converters call it and keep their own whitespace and space checks, exception types and messages.
  - Tests: none new. The existing Money specs in `tests/NodaMoney.Tests/Serialization/SystemTextJsonSerializationSpec/` and `tests/NodaMoney.Tests/Serialization/NewtonsoftJsonSerializerSpec/` must pass unchanged. Needing to change any of them is a stop condition.
  - Covers: groundwork for R2 and R3.

- U2. **System.Text.Json converter for FastMoney.**
  - Files: new `src/NodaMoney/Serialization/FastMoneyJsonConverter.cs`; new `src/NodaMoney/FastMoney.Serializable.cs` with the JSON converter attribute.
  - Work: KTD1, KTD2, KTD4, KTD5, KTD6.
  - Tests: new `tests/NodaMoney.Tests/Serialization/SystemTextJsonSerializationSpec/SerializeFastMoney.cs` and `DeserializeFastMoney.cs`, with Given/When/Then naming. Cover AE1 including the read as Money, AE7 read as FastMoney, as Money under the default context and through a no-rounding Money converter, AE2, AE3 inside a scope whose current context rounds differently, AE4, AE5, the reversed order, the invalid strings from `InvalidJsonV2TestData`, the default value round trip, and a FastMoney nested in a DTO.
  - Covers: R1, R2, R4, R5, R6.

- U3. **Type converter for FastMoney.**
  - Files: new `src/NodaMoney/Serialization/FastMoneyTypeConverter.cs`; type converter attribute added to `src/NodaMoney/FastMoney.Serializable.cs`.
  - Work: mirror Money's type converter shape. Read through the shared parser and the FastMoney constructor (KTD2), write as in KTD1, map the range error as in KTD5.
  - Tests: new `tests/NodaMoney.Tests/Serialization/NewtonsoftJsonSerializerSpec/SerializeFastMoney.cs` and `DeserializeFastMoney.cs`: round trip, reversed order, rounding to 4 decimals, out of range, invalid string. Add one test through the TypeDescriptor lookup directly, so the route is covered without Newtonsoft.
  - Covers: R3, R4, R5.

- U4. **Display text.**
  - Files: `src/NodaMoney/FastMoney.cs`.
  - Work: override the display method to return the KTD1 string (KTD7). Its doc comment says it is not a formatting API and that callers convert to Money for formatting.
  - Tests: new `tests/NodaMoney.Tests/FastMoneySpec/DisplayFastMoney.cs`: AE6 under a comma-decimal culture, and no context or record-member text in the output.
  - Covers: R7, R8.

- U5. **Docs.**
  - Files: `README.md` FastMoney section; `CHANGELOG.md` Unreleased.
  - Work: the README states that FastMoney serializes in Money's string format and reads back exactly as FastMoney and as Money with Money's normal rounding (a no-rounding Money converter keeps all 4 decimals), that its display text is that string, and that formatting and parsing still need a conversion to Money. The README also names XML, DataContract and binary support. CHANGELOG: under Added, JSON, type-converter, XML, DataContract and binary serialization support for FastMoney; under Changed, the display text; under Fixed, reading the object form fails instead of returning zero. No reporter credit.
  - Covers: R9.

- U6. **XML and ISerializable for FastMoney.**
  - Files: `src/NodaMoney/FastMoney.Serializable.cs`.
  - Work: KTD8, with the write format from KTD1.
  - Tests: new `tests/NodaMoney.Tests/Serialization/XmlSerializationSpec/SerializeFastMoney.cs` and `DeserializeFastMoney.cs` (AE8, AE9, the legacy attribute shape rejected, rounding to 4 decimals, out of range); new `tests/NodaMoney.Tests/Serialization/DataContractSerializerSpec/SerializeFastMoney.cs` (AE10); new `tests/NodaMoney.Tests/Serialization/BinaryFormatterSpec/SerializeFastMoney.cs` mirroring Money's spec, including its skip on .NET 8 and later (round trip for EUR and JPY, 4-decimal amount kept).
  - Covers: R10, R11.

---

## Verification Contract

- Build warning-free: `dotnet build NodaMoney.slnx -c Release`.
- Tests on the directly runnable legs: `dotnet test tests/NodaMoney.Tests/NodaMoney.Tests.csproj -f net11.0` and `-f net10.0`.
- Tests on the older legs: `DOTNET_ROLL_FORWARD=LatestMajor dotnet test tests/NodaMoney.Tests/NodaMoney.Tests.csproj -f net8.0` and `-f net6.0`. The net6.0 leg covers the netstandard2.1 code path. No automated run covers the net48 leg (netstandard2.0): it needs Windows, and CI runs only net6.0 to net11.0 on Ubuntu. The netstandard2.0 fallback in the shared parser is verified by the Release build only, unless the maintainer runs the net48 leg on Windows before release. Three BinaryFormatter failures on net6.0 are known and pre-existing, and the new FastMoney BinaryFormatter tests will fail there the same way. The binary tests are skipped on net8.0 and later, so binary support is verified only by the net48 leg on Windows.
- Targeted runs while working: `--filter "FullyQualifiedName~FastMoney"` and `--filter "FullyQualifiedName~Serialization"`.
- This work changes no `packages.lock.json`.

## Definition of Done

- Every R-ID is covered by a passing test or, for R9, by the README and CHANGELOG edits.
- AE1 to AE10 each exist as a test.
- The existing Money serialization specs pass without edits.
- The build is warning-free on all six targets and the test legs above pass, apart from the known BinaryFormatter failures.
- Per unit: U1 leaves Money's tests green; U2, U3 and U6 test both directions and the error paths; U4 is culture-independent; U5 matches the shipped behavior.
