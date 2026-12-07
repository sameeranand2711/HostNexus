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

### 4. Test Actual Host Behavior ✅ COMPLETE
**Priority:** HIGH  
**Reviewer:** "The highest-value next tests should build and run a real IHost"

**Scenarios verified:**
- [x] Successful startup and reverse-order shutdown via `IHost.StartAsync/StopAsync`
- [x] Cancellation during initialization
- [x] Cancellation during shutdown
- [x] Cleanup hook throwing while other modules still receive cleanup
- [x] Original startup exception remains identifiable after cleanup failures
- [x] Final registry states after success and failure

**Status:** Complete - 4 real IHost integration tests added, all passing

**Why:** Current tests invoke lifecycle methods directly. Need to verify coordinator works within hosting system.

---

### 5. Composition Regression Tests
**Priority:** MEDIUM  
**Reviewer:** "Protect composition and immutability with regression tests"

**Scenarios to verify:**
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

---

### 6. Explicit Contract Documentation
**Priority:** HIGH  
**Reviewer:** "Make the supported v1 contract explicit"

**Document alongside interfaces and quick start:**
- [x] Lifecycle hooks execute on module instance (not DI-registered)
- [x] `StopAsync` may run after partial initialization
- [x] `StopAsync` may run after failed startup
- [x] Modules must support cleanup from incomplete states
- [x] Cancellation requires cooperation from module implementations
- [ ] Remote policies and capability filters - reject unsupported values or remove from v1 API

**Status:** MODULE_CONTRACT.md created with complete contract documentation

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
- [ ] ~~Reconcile older documentation claiming production readiness~~ (moved to docs/history/)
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

**Current:** 26 tests (12 Core + 14 Hosting)

**Acceptance criteria are behavior-based, not test-count-based.**

Reviewer's guidance:
> "The proposed scenarios are useful; their number is not an acceptance criterion."

Focus on completing the required scenarios, not reaching a specific test count.

---

## Definition of Done

**v1.0 can be released when:**

1. ✅ Registration rollback handles all mutations
2. ✅ Real IHost lifecycle tests pass
3. ⚠️ Composition regression tests pass
4. ✅ Contract explicitly documented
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

**Note:** This is a planning estimate, not an acceptance criterion.

- Actual host tests: 1-2 days
- Composition regression: 1 day
- Reject unsupported config: 0.5 day
- Release workflow: 1 day
- Pilot application: 1-2 days

**Estimated total:** 4.5-6.5 days of focused work

**Completion is determined by passing the required scenarios, not by elapsed time.**
