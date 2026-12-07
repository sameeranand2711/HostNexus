# HostNexus v1.0 Completion Criteria

Based on independent review feedback, these are the requirements before recommending production adoption.

## ✅ Completed

### 1. Registration Rollback (DONE)
- ✅ Capture original ServiceDescriptors, not just count
- ✅ Restore complete state on failure (handles Replace, RemoveAll, Insert)
- ✅ Test verifies Replace rollback works correctly
- **Status:** Complete - handles all mutation types

### 2. Main Lifecycle Fixes (DONE)
- ✅ Per-module lifecycle execution
- ✅ Reverse-order cleanup respecting dependencies
- ✅ Failed module cleanup (gets StopAsync)
- ✅ Status preservation (Failed vs Stopped)
- ✅ True immutability (FrozenDictionary/FrozenSet)
- **Status:** Complete - main defects resolved

### 3. Documentation (DONE)
- ✅ Known limitations documented (DI lifecycle, remote features)
- ✅ Honest status assessment
- ✅ Workarounds provided
- **Status:** Complete - expectations clear

---

## 🎯 Required Before v1.0 Release

### 4. Test Actual Host Behavior
**Priority:** HIGH  
**Reviewer:** "The highest-value next tests should build and run a real IHost"

**Tests needed:**
- [ ] Successful startup and reverse-order shutdown via `IHost.StartAsync/StopAsync`
- [ ] Cancellation during initialization
- [ ] Cancellation during startup  
- [ ] Cancellation during shutdown
- [ ] Cleanup hook throwing while other modules still receive cleanup
- [ ] Original startup exception remains identifiable after cleanup failures
- [ ] Final registry states after success and failure

**Why:** Current tests invoke lifecycle methods directly. Need to verify coordinator works within hosting system.

**Estimated:** 7 tests

---

### 5. Composition Regression Tests
**Priority:** MEDIUM  
**Reviewer:** "Protect composition and immutability with regression tests"

**Tests needed:**
- [ ] Mutating constructor inputs after creating descriptors
- [ ] Mutating constructor inputs after creating plans
- [ ] Attempting mutation through exposed collection interfaces
- [ ] Version conflicts detection
- [ ] Dependency cycles detection
- [ ] Missing required capabilities
- [ ] Ambiguous capability providers
- [ ] Optional capabilities (present and absent)
- [ ] Disabled module required by enabled module

**Why:** Implementation improvements deserve tests that prevent accidental reversal.

**Estimated:** 9 tests

---

### 6. Explicit Contract Documentation
**Priority:** HIGH  
**Reviewer:** "Make the supported v1 contract explicit"

**Document alongside interfaces and quick start:**
- [ ] Lifecycle hooks execute on module instance (not DI-registered)
- [ ] `StopAsync` may run after partial initialization
- [ ] `StopAsync` may run after failed startup
- [ ] Modules must support cleanup from incomplete states
- [ ] Cancellation requires cooperation from module implementations
- [ ] Remote policies and capability filters are non-functional (reject or remove)

**Why:** Users need clear guarantees about what v1 supports.

---

### 7. Release Workflow
**Priority:** HIGH  
**Reviewer:** "Prepare the release workflow"

**Before recommending adoption:**
- [ ] Add CI that builds and tests from clean checkout
- [ ] Test installation from generated NuGet packages in separate consumer app
- [ ] Replace weather example with real dependent modules
- [ ] Add LICENSE file
- [ ] Add portable NuGet configuration
- [ ] Reconcile older documentation claiming production readiness
- [ ] Rebuild packages from final tested commit

**Why:** Need reproducible package-consumer check.

---

## 🚫 Explicitly Out of Scope for v1.0

**Reviewer:** "Treat file reorganization and additional features as follow-up work"

- File/folder hierarchy reorganization
- Remote availability probing (v1.1.0)
- DI-created lifecycle handlers (v1.1.0)
- Capability filtering (v1.1.0)
- Telemetry integration
- Dynamic module loading
- Automatic standalone hosting (v1.2.0)

---

## Completion Summary

**Current Test Count:** 22 (12 Core + 10 Hosting)

**Minimum Required:**
- Actual host tests: +7 = 29 total
- Composition regression: +9 = 38 total
- **Target: ~38 tests minimum**

**Reviewer's Guidance:**
> "My suggested completion criteria are: reliable registration restoration, passing real-host lifecycle tests, composition regression coverage, explicit supported behavior, and a reproducible package-consumer check. Once those are satisfied, a small pilot application will provide stronger evidence of readiness than another increase in test count."

---

## Definition of Done

**v1.0 can be released when:**

1. ✅ Registration rollback handles all mutations
2. ⚠️ Real IHost lifecycle tests pass
3. ⚠️ Composition regression tests pass
4. ⚠️ Contract explicitly documented
5. ⚠️ CI and package installation verified
6. ⚠️ Small pilot application validates real-world usage

**Not "another test count increase" but focused, high-value verification.**

---

## Pilot Application Requirements

After completing above criteria:

**Small real application that:**
- Uses at least 2 real modules with dependencies
- Demonstrates actual lifecycle hooks in action
- Runs as a real ASP.NET Core host
- Includes basic endpoint contribution
- Shows clean startup and shutdown

**Purpose:** Stronger evidence of readiness than test count

---

## Timeline Estimate

- Actual host tests: 1-2 days
- Composition regression: 1 day
- Contract documentation: 0.5 day
- Release workflow: 1 day
- Pilot application: 1-2 days

**Total:** 4.5-6.5 days of focused work

**After completion:** Genuine v1.0 release candidate suitable for production adoption
