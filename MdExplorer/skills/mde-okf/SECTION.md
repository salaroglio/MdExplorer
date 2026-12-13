
## This project keeps its documents in OKF (Open Knowledge Format)

OKF is turned on for this project (`okf:` in `.development.yml`). What follows applies to **every `.md` you create or edit here** and wins over the examples above wherever they differ.

- **Front matter with `type` first.** Every document opens with a YAML front matter whose first key is a non-empty `type`: `Slide` for a presentation, `Test` for an end-to-end test (`*.e2e.md`), `Workflow` and `Ownership` for those two documents, otherwise `Document` or a more precise word the project already uses (look at the `type` of the documents next to yours). Never change the `type` of an existing document unless asked.
- **`title`, `description`, `tags` stay at the top level.** They mean the same in OKF and in MdExplorer.
- **MdExplorer's own keys go under `mde:`**, with the same names: `author`, `date`, `email`, `document_type`, `word_section`, `reveal`, `e2e`, `mde_type`, `workflow`. Where this skill shows one of them at the top level, write it under `mde:` instead. If the document you are editing still has them at the top level, leave them where they are: the project's migration moves them.
- **Keep what you do not know.** Never drop or rename a front matter key you did not write.
- **`index.md` and `log.md` are reserved names** in OKF (the index and the change log of a folder): do not use them for an ordinary document.
- The body starts after the front matter, `## TL;DR` included.

```yaml
---
type: Slide
title: Steering committee
mde:
  author: Ada
  document_type: slides
  reveal:
    transition: fade
---
```

When you have written or changed documents, the `okf_check` tool tells which ones are not conformant and why.
