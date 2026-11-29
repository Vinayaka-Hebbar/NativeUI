using System.Collections.Immutable;
using NativeUI.Controls;
using NativeUI.Controls.MacOS;
using NativeUI.Controls.Tests;
using NativeUI.Core;
using NativeUI.Css;
using NativeUI.Graphics.Skia;
using NativeUI.Layout;
using NativeUI.Media;
using NativeUI.Sample;
using NativeUI.Tests;

if (args.Contains("--gallery"))
{
    return TestRunner.RunSuite("Sample gallery",
    [
        ("Gallery navigation reaches every compiled example", GalleryTests.VerifyNavigation)
    ]);
}

if (args.Contains("--inlines"))
{
    return TestRunner.RunSuite("Text inlines",
    [
        ("Plain values retain their fast path and inline precedence is reversible", TextInlineTests.VerifyPlainTextAndPrecedence),
        ("Compiled mixed content preserves whitespace, inheritance, and bindings", TextInlineTests.VerifyCompiledContentAndBindings),
        ("Inline ownership rejects cycles and detached content releases its owner", TextInlineTests.VerifyOwnershipAndLifetime),
        ("Formatted shaping preserves bidi text and grapheme selection", TextInlineTests.VerifyShapingAndUnicodeSelection),
        ("Mixed font metrics and styled glyph colors render through Skia", TextInlineTests.VerifyMixedFontMetricsAndDrawing),
        ("Hyperlinks handle keyboard and pointer activation without selection clicks", TextInlineTests.VerifyHyperlinkInput),
        ("Hyperlink hover underlines wrapped text and clears on exit", TextInlineTests.VerifyHyperlinkHoverUnderline),
        ("Theme color change updates inline rendering without remeasure", TextInlineTests.VerifyThemeColorChangeUpdatesInlineRenderingWithoutRemeasure),
        ("Inline font change on style invalidation triggers measure", TextInlineTests.VerifyInlineFontChangeOnStyleInvalidationTriggersMeasure)
    ]);
}

if (args.Contains("--datepicker"))
{
    return TestRunner.RunSuite("DatePicker",
    [
        ("Calendar supports single, multiple, and range selection with bounds", CalendarAndDatePickerTests.VerifyCalendarSelectionModesAndBounds),
        ("Calendar keyboard navigation moves days and months", CalendarAndDatePickerTests.VerifyCalendarKeyboardNavigation),
        ("DatePicker parses culture dates, syncs popup calendar, and validates", CalendarAndDatePickerTests.VerifyDatePickerParsingPopupAndValidation)
    ]);
}

if (args.Contains("--richtext"))
{
    return TestRunner.RunSuite("RichTextBlock",
    [
        ("RichTextBlock, CodeBlock, ISyntaxGrammar, and Markdown AST visitor", RichTextBlockTests.Run)
    ]);
}

if (args.Contains("--outline-and-selectors"))
{
    return TestRunner.RunSuite("OutlineAndSelectors",
    [
        ("CSS outline properties resolve across normal and suppressed states", OutlineAndSelectorTests.VerifyCssOutlineAndStyleProperties),
        ("StyleSheet bucketed selector resolution reflects rule additions", OutlineAndSelectorTests.VerifyBucketedStyleSheetResolution)
    ]);
}

if (args.Contains("--media-context"))
{
    return TestRunner.RunSuite("MediaContext",
    [
        ("MediaContext updates synchronously up to the limit without a render timer", MediaContextTests.VerifySynchronousUpdatesWithoutTimer),
        ("MediaContext runs frame phases in order and stops the timer when idle", MediaContextTests.VerifyFrameOrderAndIdleStop),
        ("MediaContext runs nested render callbacks in the same frame and enforces the loop limit", MediaContextTests.VerifyReentrantRenderCallbackAndLoopLimit)
    ]);
}

if (args.Contains("--textarea"))
{
    return TestRunner.RunSuite("Textarea",
    [
        ("Textarea validates required state, rows, wrapping, and read-only rules", TextareaTests.VerifyPropertiesAndValidation),
        ("Textarea resets initial values, measures rows, and lays out in Window", TextareaTests.VerifyFormResetAndMacOSWindowPlacement)
    ]);
}

if (args.Contains("--accordion"))
{
    return TestRunner.RunSuite("Accordion",
    [
        ("Accordion enforces Single/Multiple expand modes, IsCollapsible, and data attributes", AccordionTests.VerifyExpandModesAndCollapsible),
        ("Accordion keyboard navigation skips disabled items and toggles with Enter/Space", AccordionTests.VerifyKeyboardNavigation)
    ]);
}

if (args.Contains("--tabs"))
{
    return TestRunner.RunSuite("Tabs",
    [
        ("Tabs retain pages and follow selection and removals", TabControlTests.VerifySelectionAndContent),
        ("Keyboard navigation skips unavailable tabs and header buttons stay independent", TabControlTests.VerifyKeyboardAndHeaderButtons),
        ("Data templates and observable collection changes preserve unaffected pages", TabControlTests.VerifyTemplatesAndCollectionChanges),
        ("The separate indicator follows header bounds and strip placement", TabControlTests.VerifyIndicatorAndPlacement),
        ("The indicator follows header row insets inside the strip", TabControlTests.VerifyIndicatorWithInsetHeaderRow),
    ("Accordion enforces Single/Multiple expand modes, IsCollapsible, and data attributes", AccordionTests.VerifyExpandModesAndCollapsible),
    ("Accordion keyboard navigation skips disabled items and toggles with Enter/Space", AccordionTests.VerifyKeyboardNavigation),
    ("Textarea validates required state, rows, wrapping, and read-only rules", TextareaTests.VerifyPropertiesAndValidation),
    ("Textarea resets initial values, measures rows, and lays out in Window", TextareaTests.VerifyFormResetAndMacOSWindowPlacement),
        ("Compiled tab templates bind editor values and use vector close buttons", TabControlTests.VerifyCompiledSample),
        ("Editor close icons align and vertical indicators animate through the shared clock", TabControlTests.VerifyAlignmentAndAnimatedVerticalTabs)
    ]);
}

if (args.Contains("--radio"))
{
    return TestRunner.RunSuite("RadioButton",
    [
        ("Radio groups enforce exclusivity and expose routed activation", RadioButtonTests.VerifyGrouping),
        ("Radio keyboard navigation wraps, skips unavailable options, and uses one tab stop", RadioButtonTests.VerifyKeyboard),
        ("Radio form constraints remain separate from binding errors and reset through MVVM", RadioButtonTests.VerifyFormsAndBindings),
        ("Radio required state follows selection removal and enabled changes", RadioButtonTests.VerifyDynamicValidity),
        ("Explicit radio groups contain nested choices and isolate selection", RadioButtonTests.VerifyExplicitGroups),
        ("Value-based radio selection follows bindings, labels, and dynamic items", RadioButtonTests.VerifyValueSelection),
        ("Required radio groups refresh when the selected choice becomes disabled", RadioButtonTests.VerifyEnabledSelectionValidity),
        ("Structural changes during selection are reconciled without rendering callbacks", RadioButtonTests.VerifyStructuralChangesDuringSelection),
        ("Unattached ancestor moves update radio registration and preserve nested groups", RadioButtonTests.VerifyUnattachedAncestorRegistration),
        ("Duplicate radio values follow tree order without selection notifications", RadioButtonTests.VerifyDuplicateTreeOrder),
        ("Reentrant value changes each raise one selection notification", RadioButtonTests.VerifyReentrantSelectionEvents),
        ("Radio reset captures initialized bindings and removed items release subscriptions", RadioButtonTests.VerifyResetBaselineAndUnsubscription),
        ("Visibility and ancestry use separate tree notifications", RadioButtonTests.VerifySeparateTreeNotifications),
        ("Radio synchronization and focus callbacks tolerate disposal and reparenting", RadioButtonTests.VerifyDisposalAndFocusCallbacks),
        ("Registration handles temporarily disconnected items during parent callbacks", RadioButtonTests.VerifyDisconnectedRegistration),
        ("Queued selection notifications survive disposal of a selected item", RadioButtonTests.VerifyQueuedNotificationsAfterDisposal),
        ("Radio groups remain isolated and follow moves between roots", RadioButtonTests.VerifyRootChanges)
    ]);
}

if (args.Contains("--button-group"))
{
    return TestRunner.RunSuite("ButtonGroup",
    [
        ("Explicit auto width overrides natural control size in vertical groups", ViewStyleSheetTests.VerifyExplicitAutoWidth)
    ]);
}

if (args.Contains("--forms"))
{
    return TestRunner.RunSuite("Forms",
    [
        ("Forms validate, submit, gate commands, and reset through bindings", FormTests.VerifySubmissionAndReset),
        ("Fieldsets preserve the first legend exemption and ancestor restrictions", FormTests.VerifyFieldsetLegendSemantics),
        ("Binding errors work outside forms and unsubscribe when sources change", FormTests.VerifyIndependentBindingErrors),
        ("Conversion and legacy errors preserve unfinished input and model values", FormTests.VerifyConversionAndLegacyErrors),
        ("Async submission exposes completion and prevents duplicate execution", FormTests.VerifyAsyncSubmission),
        ("Nested forms are rejected and dynamic fields update aggregate validity", FormTests.VerifyNestedAndDynamicForms),
        ("Submission focuses invalid fields and handles reentrant callbacks", FormTests.VerifyValidationFocusAndReentrancy),
        ("Binding validation remains general and form validity combines both layers", FormTests.VerifyValidationLayers),
        ("Labels focus, toggle, retarget, localize, and release associations", FormTests.VerifyLabels),
        ("Compiled form sample uses ViewModel DataAnnotations and reset semantics", FormTests.VerifyCompiledSample)
    ]);
}

if (args.Contains("--focus"))
{
    return TestRunner.RunSuite("Focus",
    [
        ("Attached tab-stop state applies to arbitrary focusable elements", FocusTests.VerifyAttachedTabStop),
        ("Keyboard focus preserves navigation, visibility, pointer focus, and routed events", FocusTests.VerifyKeyboardNavigationAndPointerFocus),
        ("Logical focus scopes retain focus independently and clear detached references", FocusTests.VerifyLogicalScopesAndDetach),
        ("Keyboard focus crosses hosted roots without ancestor ownership", FocusTests.VerifyHostedRootIsolation),
        ("Platform focus reports remain authoritative and stale reports are ignored", FocusTests.VerifyPlatformFocusAuthority),
        ("Parent notifications follow attachment and focus callbacks can reparent", FocusTests.VerifyParentChangeLifecycle),
        ("Child ownership and cycles are validated before mutation", FocusTests.VerifyChildOwnershipValidation)
    ]);
}

if (args.Contains("--overlays"))
{
    return TestRunner.RunSuite("Overlays",
    [
        ("Outside presses preserve containing overlays and other roots", OverlayManagerTests.VerifyRootIsolationAndContainment),
        ("Overlay stacking follows opening order and parents close descendants", OverlayManagerTests.VerifyStackingAndParentClosure),
        ("Reparented overlays follow their new root and close on teardown", OverlayManagerTests.VerifyReparentingAndTeardown),
        ("Visual-tree attachment follows hosts and subtree moves", OverlayManagerTests.VerifyVisualTreeAttachment),
        ("Dialogs retain independent visual roots across parent detachment", OverlayManagerTests.VerifyDedicatedDialogRoot),
        ("Dismissal cannot focus content replaced by a close callback", OverlayManagerTests.VerifyDismissalCannotFocusReplacedContent),
        ("Anchor relationships remain independent of layout and stacking order", OverlayManagerTests.VerifyAnchorRelationshipsAndReopening),
        ("Dynamic reanchoring resolves current parents without layout cycles", OverlayManagerTests.VerifyDynamicReanchoring),
        ("Detached elements have no hosted overlay manager", OverlayManagerTests.VerifyDetachedLookup),
        ("Popup controls own trigger and arrow attributes", OverlayManagerTests.VerifyPopupAttributeOwnership),
        ("Rendered overlay presses dismiss outside popups", OverlayManagerTests.VerifyRenderedOverlayPressDismissal),
        ("Scrollbar presses dismiss outside popups and still scroll", OverlayManagerTests.VerifyScrollbarPressDismissal),
        ("Dismissal callbacks cannot retarget a press through closed popup content", OverlayManagerTests.VerifyDismissalDoesNotRetargetPress),
        ("Focus callbacks cannot dispatch a press into closed popup content", OverlayManagerTests.VerifyFocusCallbackCannotDispatchIntoClosedPopup),
        ("Dismissal decisions survive relationship changes in close callbacks", OverlayManagerTests.VerifyDismissalUsesStableRelationships),
        ("Logical-parent fallback cannot create popup cycles", OverlayManagerTests.VerifyFallbackRejectsCycles),
        ("Exiting overlays retain their stacking position until completion", OverlayManagerTests.VerifyExitKeepsStackPosition),
        ("Later openings register before visibility observers run", OverlayManagerTests.VerifyLaterOpeningRegistersBeforeVisibilityObservers),
        ("Non-dismissible overlays do not shield lower overlays", OverlayManagerTests.VerifyIndependentDismissalPolicy)
    ]);
}

if (args.Contains("--enabled-state"))
{
    return TestRunner.RunSuite("Enabled state",
    [
        ("Initial restrictions and command changes preserve local enabled values", EnabledStateTests.VerifyInitialAndCommandState),
        ("Observer changes serialize notifications across portal and template descendants", EnabledStateTests.VerifyNotificationReentrancy),
        ("Focus callbacks cannot leave stale disabled states", EnabledStateTests.VerifyFocusLossReentrancy),
        ("Generic routing preserves release cleanup on disabled elements", EnabledStateTests.VerifyGenericRoutingAndReleaseCleanup)
    ]);
}

if (args.Contains("--select-layout"))
{
    return TestRunner.RunSuite("Select layout", [("Trigger parts are vertically centered", SelectTests.VerifyTriggerAlignment)]);
}

if (args.Contains("--anchors"))
{
    return TestRunner.RunSuite("Anchor positioning",
    [
        ("Anchor areas follow trigger geometry", NativeUI.Controls.Tests.PositioningTests.VerifyAnchorPositioning),
        ("Anchor insets and fallbacks resolve geometry", NativeUI.Controls.Tests.PositioningTests.VerifyAnchorInsetsAndFallbacks),
        ("Later in-flow anchors are eligible", NativeUI.Controls.Tests.PositioningTests.VerifyLaterInFlowAnchor),
        ("Anchor area sizing preserves style identity and descendant percentages", PositioningTests.VerifyAnchorAreaSizing),
        ("Diagonal fallback swaps size limits without replacing style", PositioningTests.VerifyDiagonalAnchorFallback),
        ("Fallback choices persist across anchor movement and reset on target changes", PositioningTests.VerifyAnchorFallbackRetention),
        ("Anchor movement preserves unrelated measurement caches", PositioningTests.VerifyAnchorMeasurementReuse)
    ]);
}

int exitCode = TestRunner.RunSuite("NativeUI.Controls.Tests",
[
    ("Gallery navigation reaches every compiled example", GalleryTests.VerifyNavigation),
        ("Radio groups enforce exclusivity and expose routed activation", RadioButtonTests.VerifyGrouping),
        ("Radio keyboard navigation wraps, skips unavailable options, and uses one tab stop", RadioButtonTests.VerifyKeyboard),
        ("Radio form constraints remain separate from binding errors and reset through MVVM", RadioButtonTests.VerifyFormsAndBindings),
        ("Radio required state follows selection removal and enabled changes", RadioButtonTests.VerifyDynamicValidity),
        ("Explicit radio groups contain nested choices and isolate selection", RadioButtonTests.VerifyExplicitGroups),
        ("Value-based radio selection follows bindings, labels, and dynamic items", RadioButtonTests.VerifyValueSelection),
        ("Required radio groups refresh when the selected choice becomes disabled", RadioButtonTests.VerifyEnabledSelectionValidity),
        ("Structural changes during selection are reconciled without rendering callbacks", RadioButtonTests.VerifyStructuralChangesDuringSelection),
        ("Unattached ancestor moves update radio registration and preserve nested groups", RadioButtonTests.VerifyUnattachedAncestorRegistration),
        ("Duplicate radio values follow tree order without selection notifications", RadioButtonTests.VerifyDuplicateTreeOrder),
        ("Reentrant value changes each raise one selection notification", RadioButtonTests.VerifyReentrantSelectionEvents),
        ("Radio reset captures initialized bindings and removed items release subscriptions", RadioButtonTests.VerifyResetBaselineAndUnsubscription),
        ("Visibility and ancestry use separate tree notifications", RadioButtonTests.VerifySeparateTreeNotifications),
        ("Radio synchronization and focus callbacks tolerate disposal and reparenting", RadioButtonTests.VerifyDisposalAndFocusCallbacks),
        ("Registration handles temporarily disconnected items during parent callbacks", RadioButtonTests.VerifyDisconnectedRegistration),
        ("Queued selection notifications survive disposal of a selected item", RadioButtonTests.VerifyQueuedNotificationsAfterDisposal),
        ("Radio groups remain isolated and follow moves between roots", RadioButtonTests.VerifyRootChanges),
    ("Explicit auto width overrides natural control size in vertical groups", ViewStyleSheetTests.VerifyExplicitAutoWidth),
    ("TranslatePoint converts across ancestors and siblings", TranslatePointTests.VerifyAncestorsAndSiblings),
    ("TranslatePoint rejects elements without a common root", TranslatePointTests.VerifySeparateTreesThrow),
    ("The indicator follows header row insets inside the strip", TabControlTests.VerifyIndicatorWithInsetHeaderRow),
    ("Accordion enforces Single/Multiple expand modes, IsCollapsible, and data attributes", AccordionTests.VerifyExpandModesAndCollapsible),
    ("Accordion keyboard navigation skips disabled items and toggles with Enter/Space", AccordionTests.VerifyKeyboardNavigation),
    ("Textarea validates required state, rows, wrapping, and read-only rules", TextareaTests.VerifyPropertiesAndValidation),
    ("Textarea resets initial values, measures rows, and lays out in Window", TextareaTests.VerifyFormResetAndMacOSWindowPlacement),
    ("MediaContext updates synchronously up to the limit without a render timer", MediaContextTests.VerifySynchronousUpdatesWithoutTimer),
    ("MediaContext runs frame phases in order and stops the timer when idle", MediaContextTests.VerifyFrameOrderAndIdleStop),
    ("MediaContext runs nested render callbacks in the same frame and enforces the loop limit", MediaContextTests.VerifyReentrantRenderCallbackAndLoopLimit),
    ("CSS outline properties resolve across normal and suppressed states", OutlineAndSelectorTests.VerifyCssOutlineAndStyleProperties),
    ("StyleSheet bucketed selector resolution reflects rule additions", OutlineAndSelectorTests.VerifyBucketedStyleSheetResolution),
    ("Vertical View centers child on both axes with AlignItems and JustifyContent", JustifyContentLayoutTests.VerticalView_CenterJustifyAndAlign_CentersChildInBothAxes),
    ("Horizontal StackPanel distributes free width for all JustifyContent values", JustifyContentLayoutTests.HorizontalStack_JustifyContent_DistributesFreeWidth),
    ("Calendar supports single, multiple, and range selection with bounds", CalendarAndDatePickerTests.VerifyCalendarSelectionModesAndBounds),
    ("Calendar keyboard navigation moves days and months", CalendarAndDatePickerTests.VerifyCalendarKeyboardNavigation),
    ("DatePicker parses culture dates, syncs popup calendar, and validates", CalendarAndDatePickerTests.VerifyDatePickerParsingPopupAndValidation),
    ("Forms validate, submit, gate commands, and reset through bindings", FormTests.VerifySubmissionAndReset),
    ("Fieldsets preserve the first legend exemption and ancestor restrictions", FormTests.VerifyFieldsetLegendSemantics),
    ("Binding errors work outside forms and unsubscribe when sources change", FormTests.VerifyIndependentBindingErrors),
    ("Conversion and legacy errors preserve unfinished input and model values", FormTests.VerifyConversionAndLegacyErrors),
    ("Async submission exposes completion and prevents duplicate execution", FormTests.VerifyAsyncSubmission),
    ("Nested forms are rejected and dynamic fields update aggregate validity", FormTests.VerifyNestedAndDynamicForms),
    ("Submission focuses invalid fields and handles reentrant callbacks", FormTests.VerifyValidationFocusAndReentrancy),
    ("Binding validation remains general and form validity combines both layers", FormTests.VerifyValidationLayers),
        ("Labels focus, toggle, retarget, localize, and release associations", FormTests.VerifyLabels),
        ("Compiled form sample uses ViewModel DataAnnotations and reset semantics", FormTests.VerifyCompiledSample),
    ("Keyboard focus preserves navigation, visibility, pointer focus, and routed events", FocusTests.VerifyKeyboardNavigationAndPointerFocus),
    ("Logical focus scopes retain focus independently and clear detached references", FocusTests.VerifyLogicalScopesAndDetach),
    ("Keyboard focus crosses hosted roots without ancestor ownership", FocusTests.VerifyHostedRootIsolation),
    ("Platform focus reports remain authoritative and stale reports are ignored", FocusTests.VerifyPlatformFocusAuthority),
    ("Parent notifications follow attachment and focus callbacks can reparent", FocusTests.VerifyParentChangeLifecycle),
    ("Child ownership and cycles are validated before mutation", FocusTests.VerifyChildOwnershipValidation),
    ("Outside presses preserve containing overlays and other roots", OverlayManagerTests.VerifyRootIsolationAndContainment),
    ("Overlay stacking follows opening order and parents close descendants", OverlayManagerTests.VerifyStackingAndParentClosure),
    ("Reparented overlays follow their new root and close on teardown", OverlayManagerTests.VerifyReparentingAndTeardown),
    ("Visual-tree attachment follows hosts and subtree moves", OverlayManagerTests.VerifyVisualTreeAttachment),
    ("Dialogs retain independent visual roots across parent detachment", OverlayManagerTests.VerifyDedicatedDialogRoot),
    ("Dismissal cannot focus content replaced by a close callback", OverlayManagerTests.VerifyDismissalCannotFocusReplacedContent),
    ("Anchor relationships remain independent of layout and stacking order", OverlayManagerTests.VerifyAnchorRelationshipsAndReopening),
    ("Dynamic reanchoring resolves current parents without layout cycles", OverlayManagerTests.VerifyDynamicReanchoring),
    ("Detached elements have no hosted overlay manager", OverlayManagerTests.VerifyDetachedLookup),
    ("Popup controls own trigger and arrow attributes", OverlayManagerTests.VerifyPopupAttributeOwnership),
    ("Rendered overlay presses dismiss outside popups", OverlayManagerTests.VerifyRenderedOverlayPressDismissal),
    ("Scrollbar presses dismiss outside popups and still scroll", OverlayManagerTests.VerifyScrollbarPressDismissal),
    ("Dismissal callbacks cannot retarget a press through closed popup content", OverlayManagerTests.VerifyDismissalDoesNotRetargetPress),
    ("Focus callbacks cannot dispatch a press into closed popup content", OverlayManagerTests.VerifyFocusCallbackCannotDispatchIntoClosedPopup),
    ("Dismissal decisions survive relationship changes in close callbacks", OverlayManagerTests.VerifyDismissalUsesStableRelationships),
    ("Logical-parent fallback cannot create popup cycles", OverlayManagerTests.VerifyFallbackRejectsCycles),
    ("Exiting overlays retain their stacking position until completion", OverlayManagerTests.VerifyExitKeepsStackPosition),
    ("Later openings register before visibility observers run", OverlayManagerTests.VerifyLaterOpeningRegistersBeforeVisibilityObservers),
    ("Non-dismissible overlays do not shield lower overlays", OverlayManagerTests.VerifyIndependentDismissalPolicy),
    ("Initial restrictions and command changes preserve local enabled values", EnabledStateTests.VerifyInitialAndCommandState),
    ("Observer changes serialize notifications across portal and template descendants", EnabledStateTests.VerifyNotificationReentrancy),
    ("Focus callbacks cannot leave stale disabled states", EnabledStateTests.VerifyFocusLossReentrancy),
    ("Generic routing preserves release cleanup on disabled elements", EnabledStateTests.VerifyGenericRoutingAndReleaseCleanup),
    ("Nested image page applies its compiled desktop CSS in both themes", ImageAndGeometryTests.ImagePageUsesItsCompiledStylesOnDesktop),
    ("Image/vector PercentageSizingUsesDefiniteDimensions", ImageAndGeometryTests.PercentageSizingUsesDefiniteDimensions),
    ("Image/vector SvgTextKeepsDocumentOrder", ImageAndGeometryTests.SvgTextKeepsDocumentOrder),
    ("Image/vector CompiledFactoryIsRetainedAndInvalidatesOnce", ImageAndGeometryTests.CompiledFactoryIsRetainedAndInvalidatesOnce),
    ("Image/vector SampleContainsWorkingImagePage", ImageAndGeometryTests.SampleContainsWorkingImagePage),
    ("Compiled gradient SVG matches runtime rendering", NativeUI.Controls.Tests.ImageAndGeometryTests.CompiledGradientMatchesRuntimeSvg),
    ("Typed SVG definitions render local references, clipping, masks, and text", NativeUI.Controls.Tests.ImageAndGeometryTests.TypedDefinitionsRenderReferencesClipsMasksAndText),
    ("Google SVG resource compiles, embeds, and renders", ImageAndGeometryTests.GoogleSvgResourceIsCompiledAndEmbedded),
    ("Image/vector SvgAndArcsRenderWithActualSkia", ImageAndGeometryTests.SvgAndArcsRenderWithActualSkia),
    ("PresentationSource tracks RootVisual, FromVisual, and hosted root ownership", PresentationSourceTests.VerifyRootVisualAndFromVisual),
    ("PresentationSource assigns monotonic NodeIds without reuse", PresentationSourceTests.VerifyNodeIdAssignmentAndMonotonicity),
    ("Relayout boundary stops invalidation and LayoutManager re-lays out the subtree", LayoutManagerTests.VerifyRelayoutBoundaryStopsInvalidation),
    ("LayoutManager skips detached elements and descendants already covered by an ancestor", LayoutManagerTests.VerifyExecuteLayoutPassSkipsDetachedAndRedundantDescendants),
    ("Prepaint publishes Bounds and DescendantBounds with clipping", LayoutManagerTests.VerifyPrepaintPublishesBoundsAndDescendantBounds),
    ("PresentationSource runs frame phases in order", LayoutManagerTests.VerifyFramePhasesOrder),
    ("Hit testing uses DescendantBounds and last-hit cache without LayoutBox", LayoutManagerTests.VerifyDescendantBoundsHitTestingAndLastHitCache),
    ("Animation roots notify only on idle-to-active transitions", AnimationClockLifecycleTests.VerifyRootActivationNotifications),
    ("Animation registration rolls back after frame notification fails", AnimationClockLifecycleTests.VerifyRegistrationNotificationFailure),
    ("Animation rollback preserves a reentrant replacement registration", AnimationClockLifecycleTests.VerifyRollbackPreservesReplacement),
    ("Animation observation failure releases the failed registration", AnimationClockLifecycleTests.VerifyObservationFailure),
    ("Failed animation root attachment restores the previous presentation", AnimationClockLifecycleTests.VerifyFailedAttachmentRestoresPreviousRoot),
    ("Failed animation root attachment preserves a reentrant attachment", AnimationClockLifecycleTests.VerifyFailedAttachmentPreservesReentrantLifetime),
    ("Root detach completes membership changes when notification fails", AnimationClockLifecycleTests.VerifyFailedDetachNotificationKeepsCountsConsistent),
    ("Animation root lifetimes release exactly one attachment", AnimationClockLifecycleTests.VerifyAttachmentLifetime),
    ("Nested animation ticks advance other roots independently", AnimationClockLifecycleTests.VerifyNestedTicksAcrossRoots),
    ("Animation clock follows dispatcher access decisions", AnimationClockLifecycleTests.VerifyDispatcherAccess),
    ("Animation drivers preserve application motion policy and reject underflow", AnimationClockLifecycleTests.VerifyDriverMotionPolicyAndBalancedRemoval),
    ("Animation clock suspends hidden and detached tree targets", AnimationTests.VerifyVisibleTreeTargets),
    ("Animation membership follows ancestor reparenting and visibility", AnimationTests.VerifyAncestorChangesUpdateCachedMembership),
    ("Animation targets follow hosted dialog root lifetime", AnimationTests.VerifyHostedDialogRootOwnership),
    ("Animation frames do not reread ancestor visibility", AnimationTests.VerifyFramesDoNotReadAncestorVisibility),
    ("Animation membership follows portal open and close state", AnimationTests.VerifyPortalVisibilityUpdatesMembership),
    ("Animation clock handles registration changes and nested ticks", AnimationTests.VerifyRegistrationChangesDuringTick),
    ("Animation clock recovers after a callback throws", AnimationTests.VerifyTickRecoversAfterException),
    ("Animation clock does not allocate on steady-state ticks", AnimationTests.VerifyClockDoesNotAllocatePerTick),
    ("Control supports CSS Class styling, inline C# Style overrides, and application theme changes", TestClassAndInlineStyleSystem),
    ("Desktop LayoutEngine and SkiaSurface render the input sample and re-render on ViewModel change", TestDesktopSkiaRenderingAndBindingUpdate),
    ("HarfBuzz SkiaTextShaper and SkiaTextLayout support hit-testing, word boundaries, wrapped selection rects, and disposal", TestHarfBuzzTextShapingAndHitTesting),
    ("Selection follows font bounds with balanced line spacing and accurate cluster hit-testing", NativeUI.Controls.Tests.SelectionGeometryTests.Verify),
    ("Text inherits its parent's CSS font family and preserves local overrides", NativeUI.Controls.Tests.FontInheritanceTests.Verify),
    ("Style resolution inherits text properties and respects explicit CSS and inline overrides", NativeUI.Controls.Tests.StyleResolutionTests.VerifyInheritanceAndOverrides),
    ("Relative CSS lengths use inherited and final font sizes", NativeUI.Controls.Tests.StyleResolutionTests.VerifyRelativeLengths),
    ("Unchanged styles skip repaint while inherited and theme changes invalidate affected elements", NativeUI.Controls.Tests.StyleResolutionTests.VerifyInvalidation),
    ("Desktop Window supports pointer drag selection, double-click word selection, and async clipboard copy", TestDesktopWindowTextSelectionAndClipboard),
    ("C# stylesheets apply typed rules by specificity, order, and inline override", NativeUI.Controls.Tests.StyleSheetTests.VerifyRuleMatchingAndPrecedence),
    ("C# stylesheets respond to hover and descendant selectors", NativeUI.Controls.Tests.StyleSheetTests.VerifyHoverAndDescendants),
    ("Typed selectors compute complete specificity and ancestor order", NativeUI.Controls.Tests.StyleSheetTests.VerifySelectorSpecificity),
    ("Selector constructors reject uninitialized and null values", NativeUI.Controls.Tests.StyleSheetTests.VerifySelectorValidation),
    ("CSS variables resolve through the cascade without copied scopes", NativeUI.Controls.Tests.StyleResolutionTests.VerifyVariablesResolveThroughTheCascade),
    ("Inherited CSS aliases resolve in their declaring environment", NativeUI.Controls.Tests.StyleResolutionTests.VerifyInheritedVariablesKeepTheirComputedContext),
    ("Public variable environments preserve names and local change notifications", NativeUI.Controls.Tests.StyleResolutionTests.VerifyPublicVariableEnvironmentsAndCaseSensitivity),
    (":root rules supply global variables and style only the root element", NativeUI.Controls.Tests.StyleResolutionTests.VerifyRootRuleMatching),
    ("Platform specific styling rules match based on Application.Current.Platform", NativeUI.Controls.Tests.StyleResolutionTests.VerifyPlatformSpecificStyling),
    ("Deferred style resolution skips eager work and preserves exception and reentrancy safety", NativeUI.Controls.Tests.StyleResolutionTests.VerifyDeferredStyleResolutionAndSafety),
    ("Compound selector distinguishes elementType, attributes, and clrType", NativeUI.Controls.Tests.StyleSheetTests.VerifyCompoundSelectorDistinctions),
    ("Routed events follow direct, tunnel, and bubble order", NativeUI.Controls.Tests.PointerRoutingTests.VerifyRoutingOrder),
    ("Routed events preserve source, honor Handled, and remove registrations", NativeUI.Controls.Tests.PointerRoutingTests.VerifyHandledSourceAndRemoval),
    ("Routed events snapshot the route and handlers before dispatch", NativeUI.Controls.Tests.PointerRoutingTests.VerifyDispatchSnapshots),
    ("RoutedEventHandlerStore manages handler lifecycle and on-demand observers", NativeUI.Controls.Tests.PointerRoutingTests.VerifyRoutedEventHandlerStoreLifecycle),
    ("Hover updates state before ordered enter and exit events and drives descendant selectors", NativeUI.Controls.Tests.PointerRoutingTests.VerifyHoverOrderAndSelectors),
    ("Hit-testing uses the topmost visible element and dispatches once per native event", NativeUI.Controls.Tests.PointerRoutingTests.VerifyHitTestingAndSingleDispatch),
    ("A stationary pointer is reevaluated after layout changes without recursive rendering", NativeUI.Controls.Tests.PointerRoutingTests.VerifyStationaryPointerRefresh),
    ("The text cursor and selection drag survive leaving the text until release or cancellation", NativeUI.Controls.Tests.PointerRoutingTests.VerifyCursorAndSelectionDrag),
    ("Selection styles resolve inheritance, variables, specificity, and themes separately", NativeUI.Controls.Tests.SelectionStyleTests.VerifyResolution),
    ("Selection paints with complementary clips and reuses shaped layouts", NativeUI.Controls.Tests.SelectionStyleTests.VerifyPaintingOrderAndLayoutReuse),
    ("Clipping to a region paints overlapping translucent selection rectangles once", NativeUI.Controls.Tests.SelectionStyleTests.VerifyClipPaintsTranslucentRegionOnce),
    ("View-scoped stylesheets apply to owning view and descendants, not siblings", NativeUI.Controls.Tests.ViewStyleSheetTests.VerifyScopedApplicationAndDescendants),
    ("Outer and inner View stylesheets respect specificity over sheet depth", NativeUI.Controls.Tests.ViewStyleSheetTests.VerifyOuterAndInnerSpecificityAndPrecedence),
    ("View stylesheet rules respect declaration order for ties", NativeUI.Controls.Tests.ViewStyleSheetTests.VerifyDeclarationOrderInSameSheet),
    ("Inline Style overrides View stylesheet declarations", NativeUI.Controls.Tests.ViewStyleSheetTests.VerifyInlineOverridesViewStyleSheet),
    ("View stylesheet rules match ancestor relationships", NativeUI.Controls.Tests.ViewStyleSheetTests.VerifyAncestorSelectorMatching),
    ("Relative CSS lengths resolve against effective font size from View stylesheet", NativeUI.Controls.Tests.ViewStyleSheetTests.VerifyRelativeFontLengthsUseEffectiveFontSize),
    ("Theme variables in View stylesheets resolve via active resolver", NativeUI.Controls.Tests.ViewStyleSheetTests.VerifyThemeVariablesResolution),
    ("Replacing or removing View stylesheet recomputes subtree and avoids redundant invalidation", NativeUI.Controls.Tests.ViewStyleSheetTests.VerifyStyleSheetReplacementAndRemoval),
    ("Menu items align labels, shortcuts, and checkmarks in compact rows", NativeUI.Controls.Tests.MenuItemTests.VerifyRowLayout),
    ("Menu item part updates preserve the icon gutter and existing label", NativeUI.Controls.Tests.MenuItemTests.VerifyPartUpdates),
    ("Button width fits its text while Text fills the available width", NativeUI.Controls.Tests.ButtonTests.VerifyLayoutFitsText),
    ("Fit-content width covers children and wrapping, and yields to an explicit width", NativeUI.Controls.Tests.ButtonTests.VerifyFitContentWidth),
    ("Application exposes a View as its MainView through IView", NativeUI.Controls.Tests.ApplicationTests.VerifyMainView),
    ("A compiled binding follows Application.CurrentTheme", NativeUI.Controls.Tests.ApplicationTests.VerifyCurrentThemeBinding),
    ("Width and Height on an element and its Style are one value", NativeUI.Controls.Tests.StyleResolutionTests.VerifyForwardedSizeProperties),
    ("Metadata defaults yield to stylesheets and inline styles", NativeUI.Controls.Tests.StyleResolutionTests.VerifyMetadataDefaults),
    ("Button pointer pressed and release lifecycle raises Click event", NativeUI.Controls.Tests.ButtonTests.VerifyPointerLifecycleAndClick),
    ("Button pointer exit cancels pressed state without click", NativeUI.Controls.Tests.ButtonTests.VerifyPointerExitCancelsPressed),
    ("Button executes command and synchronizes IsEnabled with CanExecute", NativeUI.Controls.Tests.ButtonTests.VerifyCommandExecutionAndCanExecute),
    ("Button default cursor is Pointer and accepts CSS cursor styling", NativeUI.Controls.Tests.ButtonTests.VerifyCssCursorStyling),
    ("Drawing consumes completed geometry without measuring or publishing again", VisualTreeRendererTests.VerifyDrawingUsesCompletedLayout),
    ("Completed root and portal geometry is shared with overlays", VisualTreeRendererTests.VerifyCompletedPortalGeometry),
    ("Layout without drawing releases retained text on renderer disposal", VisualTreeRendererTests.VerifyLayoutWithoutDrawingReleasesText),
    ("VisualTreeRenderer layout failure rolls back and preserves retained layouts", NativeUI.Controls.Tests.VisualTreeRendererTests.VerifyLayoutFailureRollbackPreservesRetainedLayouts),
    ("VisualTreeRenderer reliably balances Save and Restore on drawing exception", NativeUI.Controls.Tests.VisualTreeRendererTests.VerifyReliableContextRestoreOnException),
    ("VisualTreeRenderer clips children to rounded container when ClipToBounds is true", NativeUI.Controls.Tests.VisualTreeRendererTests.VerifyRoundedContainerClipping),
    ("VisualTreeRenderer composites group opacity via SaveLayer", NativeUI.Controls.Tests.VisualTreeRendererTests.VerifyGroupOpacityCompositing),
    ("VisualTreeRenderer throws ObjectDisposedException after disposal", NativeUI.Controls.Tests.VisualTreeRendererTests.VerifyDisposedRendererThrows),
    ("VisualTreeRenderer notifies SizeChanged on initial layout and dimension updates", NativeUI.Controls.Tests.VisualTreeRendererTests.VerifySizeChangedEvent),
    ("CanvasView OnDraw virtual method is invoked during rendering", NativeUI.Controls.Tests.CanvasViewTests.VerifyVirtualOnDraw),
    ("CanvasView Draw event is raised during rendering with bounds", NativeUI.Controls.Tests.CanvasViewTests.VerifyDrawEvent),
    ("CanvasView runs OnDraw before the Draw event", NativeUI.Controls.Tests.CanvasViewTests.VerifyOnDrawRunsBeforeDrawEvent),
    ("CanvasView fills the width and does not draw without a height", NativeUI.Controls.Tests.CanvasViewTests.VerifyFillsWidthAndSkipsDrawingWithoutHeight),
    ("CanvasView InvalidateCanvas raises VisualInvalidated", NativeUI.Controls.Tests.CanvasViewTests.VerifyInvalidateVisual),
    ("VisualTreeRenderer translates, clips, and renders CanvasView", NativeUI.Controls.Tests.CanvasViewTests.VerifyVisualTreeRendererDrawsCanvas),
    ("Anchor areas follow trigger geometry", NativeUI.Controls.Tests.PositioningTests.VerifyAnchorPositioning),
    ("Anchor insets and ordered fallbacks resolve geometry", NativeUI.Controls.Tests.PositioningTests.VerifyAnchorInsetsAndFallbacks),
    ("In-flow anchors can follow their positioned target in tree order", NativeUI.Controls.Tests.PositioningTests.VerifyLaterInFlowAnchor),
    ("Anchor area sizing preserves style identity and descendant percentages", PositioningTests.VerifyAnchorAreaSizing),
    ("Diagonal fallback swaps size limits without replacing style", PositioningTests.VerifyDiagonalAnchorFallback),
    ("Fallback choices persist across anchor movement and reset on target changes", PositioningTests.VerifyAnchorFallbackRetention),
    ("Anchor movement preserves unrelated measurement caches", PositioningTests.VerifyAnchorMeasurementReuse),
    ("Relative positioning offsets element without shifting sibling flow", NativeUI.Controls.Tests.PositioningTests.VerifyRelativePositioningDoesNotShiftSiblings),
    ("Absolute positioning resolves top and right offsets relative to card", NativeUI.Controls.Tests.PositioningTests.VerifyAbsolutePositioningOffsets),
    ("Absolute positioning pins width when both left and right are set", NativeUI.Controls.Tests.PositioningTests.VerifyAbsolutePositioningPinsWidthWithLeftAndRight),
    ("Absolute positioning sizes to content when width is unset", NativeUI.Controls.Tests.PositioningTests.VerifyAbsolutePositioningSizesToContentWhenWidthUnset),
    ("Positioned elements are ordered after in-flow siblings for drawing and hit testing", NativeUI.Controls.Tests.PositioningTests.VerifyPositionedElementsOrderedAfterInFlowSiblings),
    ("Portal defaults to Fixed position and skips normal layout flow", NativeUI.Controls.Tests.PositioningTests.VerifyPortalDefaultsToFixedPositionAndSkipsFlow),
    ("Absolute child extends scroll container extent and moves with scroll offset", NativeUI.Controls.Tests.PositioningTests.VerifyAbsoluteChildExtendsScrollExtentAndScrolls),
    ("Absolute positioning applies margin once without double offset", NativeUI.Controls.Tests.PositioningTests.VerifyAbsolutePositioningAppliesMarginOnce),
    ("Absolute positioning resolves against nearest positioned ancestor", NativeUI.Controls.Tests.PositioningTests.VerifyAbsolutePositioningUsesNearestPositionedAncestor),
    ("Fixed positioning against viewport and immunity from scroll translation", NativeUI.Controls.Tests.PositioningTests.VerifyFixedPositioningAgainstViewportAndScrollImmunity),
    ("Text measurement obeys fit-content rather than stretching", NativeUI.Controls.Tests.PositioningTests.VerifyTextMeasurementObeysFitContent),
    ("white-space nowrap keeps text on one line", NativeUI.Controls.Tests.TextOverflowTests.VerifyNoWrapKeepsOneLine),
    ("text-overflow ellipsis shortens text to the available width", NativeUI.Controls.Tests.TextOverflowTests.VerifyEllipsisShortensToWidth),
    ("Select vertically centers its trigger parts", SelectTests.VerifyTriggerAlignment),
    ("Select shows the placeholder and the selected item", NativeUI.Controls.Tests.SelectTests.VerifyValueShowsPlaceholderAndSelectedItem),
    ("Select opens and closes its drop-down from the keyboard", NativeUI.Controls.Tests.SelectTests.VerifyDropDownOpensAndClosesFromKeyboard),
    ("Select arrow keys change the selection while closed", NativeUI.Controls.Tests.SelectTests.VerifyArrowKeysSelectWhileClosed),
    ("Select reports a missing selection and resets", NativeUI.Controls.Tests.SelectTests.VerifyRequiredValidityAndReset)
]);

return exitCode;

static void TestClassAndInlineStyleSystem()
{
    using GalleryView gallery = new();
    View view = gallery;
    StackPanel brand = (StackPanel)(gallery.AppNav.PaneHeader ?? throw new InvalidOperationException("Missing brand header."));
    Text title = (Text)brand.Children[1];
    Assert.Equal("gallery-root", view.Class);
    Assert.Equal("gallery-brand-title", title.Class);
    Assert.Equal(18.0, title.ComputedStyle.FontSize);
    Assert.Equal(FontWeight.ExtraBold, title.ComputedStyle.FontWeight);

    // Verify inline Style = new() { ... } works standalone and overrides CSS class properties
    Text styledBadge = new()
    {
        Class = "gallery-brand-title",
        Value = "Submit",
        Style = new()
        {
            BackgroundColor = Colors.Blue,
            Color = Colors.White,
            Padding = new(12, 8),
            BorderRadius = 6
        }
    };
    view.Children.Add(styledBadge);

    Assert.Equal(Colors.Blue, styledBadge.ComputedStyle.BackgroundColor);
    Assert.Equal(Colors.White, styledBadge.ComputedStyle.TextColor);
    Assert.Equal(new Thickness(12, 8), styledBadge.ComputedStyle.Padding);
    Assert.Equal(6.0, styledBadge.ComputedStyle.BorderRadius);
    // Retains FontSize from .gallery-brand-title class because inline Style did not override FontSize
    Assert.Equal(18.0, styledBadge.ComputedStyle.FontSize);

    // Mutating inline Style triggers immediate recomputation
    styledBadge.Style.BorderRadius = 10;
    Assert.Equal(10.0, styledBadge.ComputedStyle.BorderRadius);

    // Changing the application theme re-evaluates @media (prefers-color-scheme: dark)
    using TestTheme testTheme = new();
    testTheme.Apply(gallery, Theme.Light);
    Color? lightTitleColor = title.ComputedStyle.TextColor;
    IUIElement element = title;
    ThemeValue<Color> textColorToken = new("--color-text");
    Assert.Equal(lightTitleColor, CssStyleResolver.Instance.ResolveColor(textColorToken, element));
    ComputedStyle beforeResolution = element.ComputedStyle;
    Assert.Equal(beforeResolution, CssStyleResolver.Instance.ResolveStyle(element));
    Assert.Same(beforeResolution, element.ComputedStyle);

    testTheme.Apply(gallery, Theme.Dark);
    Color? darkTitleColor = title.ComputedStyle.TextColor;
    Assert.Equal(darkTitleColor, CssStyleResolver.Instance.ResolveColor(textColorToken, element));

    Assert.False(EqualityComparer<Color?>.Default.Equals(lightTitleColor, darkTitleColor));
}

static void TestDesktopSkiaRenderingAndBindingUpdate()
{
    HelloViewModel viewModel = new();
    InputSampleView view = new()
    {
        DataContext = viewModel
    };

    using Window window = new()
    {
        Width = 640,
        Height = 360,
        ScaleFactor = 2.0f,
        Content = view
    };

    Assert.True(window.RenderCount >= 1);

    LayoutState initialTitleState = ((ILayoutNode)view.GreetingText).LayoutState!;
    Assert.True(initialTitleState.ContentBox.Width > 50, "Expected non-zero measured Skia text width.");

    int countBeforeUpdate = window.RenderCount;

    // Mutate observable ViewModel property and verify incremental frame repaint without recreating controls
    Text originalTitleInstance = view.GreetingText;
    viewModel.UserName = "NativeUI";

    Assert.Same(originalTitleInstance, view.GreetingText);
    Assert.Equal("Hello, NativeUI", view.GreetingText.Value);
    Assert.True(window.RenderCount > countBeforeUpdate, "Expected desktop window to repaint on bound property change.");
}

static void TestHarfBuzzTextShapingAndHitTesting()
{
    ComputedStyle style = new()
    {
        FontSize = 16.0,
        FontWeight = FontWeight.Normal
    };

    Size measured = SkiaTextShaper.Shared.MeasureText("Hello NativeUI World", new Size(400, 100), style);
    Assert.True(measured.Width > 50);
    Assert.True(measured.Height > 10);

    ITextLayout layout = SkiaTextShaper.Shared.CreateTextLayout(
        "Hello NativeUI World\nSecond Line Text",
        new Size(400, 200),
        style);

    Assert.Equal(2, layout.Lines.Length);

    TextHitTestResult hitStart = layout.HitTestPoint(new Point(1, 4));
    Assert.Equal(0, hitStart.Range.Start);
    Assert.True(hitStart.IsInside);

    TextRange word = layout.GetWordRangeAt(7);
    Assert.Equal("NativeUI", layout.Text.Substring(word.Start, word.Length));

    ImmutableArray<Rect> multiLineRects = layout.HitTestTextRange(6, layout.Text.Length - 6);
    Assert.Equal(2, multiLineRects.Length);

    if (layout is IDisposable disposableLayout)
    {
        disposableLayout.Dispose();
    }
}

static void TestDesktopWindowTextSelectionAndClipboard()
{
    InMemoryClipboard clipboard = new();
    HelloViewModel viewModel = new();
    InputSampleView view = new()
    {
        DataContext = viewModel
    };

    Assert.True(view.GreetingText.IsTextSelectionEnabled);

    using Window window = new(clipboard: clipboard)
    {
        Width = 640,
        Height = 360,
        ScaleFactor = 2.0f,
        Content = view
    };

    LayoutState titleState = ((ILayoutNode)view.GreetingText).LayoutState!;
    Point doubleClickPoint = new(titleState.ContentBox.X + 10, titleState.ContentBox.Y + (titleState.ContentBox.Height * 0.5));

    // Double-click selects the first word of the sample greeting ("Nothing")
    window.HandlePointerPressed(doubleClickPoint, clickCount: 2);
    Assert.True(view.GreetingText.HasSelection);
    Assert.Equal("Nothing", view.GreetingText.SelectedText);

    // Cmd+C / Ctrl+C copies the selected text to the window's IClipboard
    bool copied = window.HandleKeyDownAsync("c", commandOrControl: true).GetAwaiter().GetResult();
    Assert.True(copied);
    Assert.Equal("Nothing", clipboard.GetTextAsync().GetAwaiter().GetResult());

    // Drag selection across the sample greeting
    Point dragStart = new(titleState.ContentBox.X + 2, titleState.ContentBox.Y + (titleState.ContentBox.Height * 0.5));
    Point dragEnd = new(titleState.ContentBox.X + titleState.ContentBox.Width - 2, titleState.ContentBox.Y + (titleState.ContentBox.Height * 0.5));
    window.HandlePointerPressed(dragStart, clickCount: 1);
    window.HandlePointerMoved(dragEnd, isPressed: true);
    window.HandlePointerReleased(dragEnd);
    Assert.True(view.GreetingText.SelectionLength > 5);
}

file sealed class InMemoryClipboard : IClipboard
{
    private string? _text;

    public ValueTask SetTextAsync(string text)
    {
        _text = text;
        return ValueTask.CompletedTask;
    }

    public ValueTask<string?> GetTextAsync()
    {
        return ValueTask.FromResult(_text);
    }
}
