# RC1 requires evidence from a packaged consumer.

Record the candidate SHA, toolchain, logs and exceptions in #157. Keep publication separate from the rehearsal.

- [ ] Install the packed templates and NuGets in a clean directory. Build and run the dispatch journeys with authentication and persistent data.
- [ ] Publish the consumer with Native AOT and exercise generated routes, templates, forms and optional assets.
- [ ] Review both public API baselines. Document migrations and resolve outstanding shared contracts before freezing the RC surface.
- [ ] Run the [test matrix](testing-strategy.md). Link failures to issues and resolve release blockers before tagging.
- [ ] Compare runtime and compiled renders, patch costs, allocations and compressed sizes against the previous preview on the same runner. Explain regressions against agreed budgets.
- [ ] Rehearse versioning, installation and rollback. Check package contents, licences, release notes and upgrade instructions.

After RC1, review any proposed contractual change explicitly and repeat affected checks before release.
