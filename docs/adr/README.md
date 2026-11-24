# Broiler.UI ADR Index

These records define the core UI architecture, RichEdit family, document-model
promotion, filesystem topology, Formatting Codes view, and the controls Broiler
Code needs. ADR 0018 supersedes the model *placement* in ADRs 0013 and 0014;
their remaining design decisions still apply. Accepted and partially superseded
records are retained for traceability. Current follow-up work is in
[the component roadmap](../roadmap.md).

ADRs 0021 to 0024 were approved during Broiler Code Phase 0. They record
Broiler.UI decisions, not product decisions: the product context is in
[the Broiler Code architecture](../../../docs/architecture/broiler-code.md).

| ADR | Topic |
|---|---|
| [0001](0001-ui-root-and-per-type-assembly-rule.md) | UI root and per-type assembly rule |
| [0002](0002-logical-versus-native-windows.md) | Logical versus native windows |
| [0003](0003-graphics-submission-boundary.md) | Graphics submission boundary |
| [0004](0004-input-and-text-service-boundary.md) | Input and text-service boundary |
| [0005](0005-ui-context-and-reentrancy.md) | UI context and reentrancy |
| [0006](0006-layout-protocol.md) | Layout protocol |
| [0007](0007-implementation-factories.md) | Implementation factories |
| [0008](0008-accessibility-semantic-bridge.md) | Accessibility semantic bridge |
| [0009](0009-edit-text-model.md) | Edit text model |
| [0010](0010-theme-and-visual-state-model.md) | Theme and visual state model |
| [0011](0011-compatibility-removal.md) | Compatibility removal |
| [0012](0012-package-repository-topology.md) | Package/repository topology |
| [0013](0013-richedit-assembly-boundaries-and-dom-adapter.md) | RichEdit assembly boundaries and DOM adapter policy |
| [0014](0014-rich-text-document-model.md) | Rich text document model |
| [0015](0015-formatting-command-model.md) | Formatting command model |
| [0016](0016-rich-clipboard-and-html-sanitization.md) | Rich clipboard and HTML sanitization |
| [0017](0017-richedit-accessibility-semantics.md) | RichEdit accessibility semantics |
| [0018](0018-richedit-document-model-promotion.md) | RichEdit document model promotion (to `Broiler.Documents.Model`) |
| [0019](0019-directory-structure-topology.md) | Directory structure topology |
| [0020](0020-formatting-code-view-and-writer-integration.md) | Formatting Code view and Writer integration |
| [0021](0021-code-editor-control-family.md) | CodeEditor control family |
| [0022](0022-virtualized-text-semantics-and-ime.md) | Virtualized text semantics and bounded IME queries |
| [0023](0023-tree-view-control.md) | TreeView control |
| [0024](0024-tab-view-document-behavior.md) | TabView document behavior |
| [0025](0025-host-window-breakout.md) | Host-window break-out for secondary windows |
| [0026](0026-owner-drawn-window-chrome.md) | Owner-drawn window chrome and break-out by default |
| [0027](0027-accessible-names-labels-and-hidden-content.md) | Accessible names, label relations, and hidden content |
| [0028](0028-disclosure-validation-structure-and-visible-bounds.md) | Disclosure state, validation relations, structure events, and visible bounds |
| [0029](0029-selection-text-high-contrast-and-text-fit.md) | Selection text, state fills, the high-contrast flag, and controls that fit larger text |
| [0030](0030-layout-invalidation-hidden-tabs-and-input-direction.md) | Layout invalidation, hidden tab layout, input direction, keyboard scope, and tree row semantics |
| [0031](0031-tab-view-page-clip-header-marks-accent-text-and-toggle-text.md) | Tab view page clip, header focus and selection marks, accent text, and disclosure toggle text |
| [0032](0032-focus-rings-on-the-drawn-fill-and-focus-hand-off-from-scroll-stops.md) | Focus rings on the fill they are drawn on, and focus hand-off from a scroll stop |
| [0033](0033-scrollbar-theme-roles-and-a-drop-down-arrow-that-grows-with-the-font.md) | Scrollbar theme roles, and a drop-down arrow that grows with the font |
| [0034](0034-unread-dot-on-the-selection-list-frame-and-ring-over-its-bar-and-form-ring-room.md) | The unread dot on the selection, the list's frame and ring over its bar, room for rings and feedback in forms, and a scroll stop that follows the view as arranged |
| [0035](0035-printing-host-capability-print-dialog-and-preview.md) | Printing: a host capability, an owner-drawn print dialog, and a preview that replays pages |
| [0036](0036-stage-design-family-and-media-controls.md) | Stage design family, 2D spatial navigation, and media controls |
