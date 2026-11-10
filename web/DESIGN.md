# Product OS frontend design

Product OS is a working interface for product managers who track projects and programs. This contract adapts the supplied Precision Futurism guide to the dashboard, registers, and workspace shell.

## Design priorities

- **Visual personality.** Use an operational interpretation of Precision Futurism. A compact metric strip and structured panels support scanning. Keep the workspace switcher and links to underlying records prominent.
- **Purposeful color.** Use Cobalt and lilac. Cool slate surfaces support cobalt actions, selection, and keyboard focus in light mode. Indigo surfaces and lighter blue actions provide the dark counterpart. Reserve lilac for Insights. Status uses a separate palette and always has a text label or icon.
- **Execution.** Use system fonts, a 4px spacing rhythm, 10px control radii, 16px panel radii, and deliberate light and dark surfaces. Use subtle borders and restrained depth. Reserve motion for feedback and the navigation drawer, and respect reduced motion.
- **Technology.** Build with the existing Angular, PrimeNG Aura, PrimeIcons, and SCSS stack. Use semantic HTML and native controls for keyboard and touch behavior. Keep the standalone frontend independent of remote font or image requests.

## Tokens and layout

[`src/_precision-futurism.scss`](src/_precision-futurism.scss) is the Product OS source for shared roles. The PrimeNG preset in [`src/app/app.config.ts`](src/app/app.config.ts) maps Aura to those roles. Add an explicit role before introducing a new color in a component. User-selected workspace colors are record data.

Use 28px page titles, 20px panel titles, 16px body text, and 14px labels or dense data. Use tabular numerals for metrics. Limit longer reading copy to 68 characters per line. Keep the app content within 1440px.

At desktop widths, use a persistent sidebar and give the main working panel the most space. At tablet and phone widths, use drawer navigation and stack content in reading order. Keep search and the workspace switcher available. Aim for 44px targets for touch controls and keep any wide table scrolling inside its own region.

## States and review

- Distinguish loading, empty, failed, and partial responses. Display zero only after successful retrieval. Give recoverable errors a retry action. Label synthetic data where its provenance is known.
- Keep keyboard focus visible. For new surfaces, check body and label contrast at 4.5:1 and control boundaries at 3:1. Measure actual rendered pairs in both themes and check keyboard behavior and reduced motion separately.
- Review the dashboard at phone, tablet, and desktop widths before extending its layout patterns to another screen. Confirm the primary workflow works in both themes.
- Write new copy so it can be localized as complete messages, with explicit locale handling for formatted values. Spanish translation is a separate implementation task.
