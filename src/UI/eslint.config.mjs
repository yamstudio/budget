import eslint from '@eslint/js'
import eslintReact from '@eslint-react/eslint-plugin'
import tseslint from 'typescript-eslint'
import { defineConfig } from 'eslint/config'

export default defineConfig(
  eslint.configs.recommended,
  eslintReact.configs['recommended-typescript'],
  // Written by oazapfts from the API spec (raw JSON bodies come out as `any`).
  { ignores: ['src/lib/api/generated.ts'] },
  {
    // Type-aware rules (no-floating-promises, no-misused-promises, await-thenable, ...) for the app code, which tsconfig covers.
    files: ['src/**/*.{ts,tsx}'],
    extends: [tseslint.configs.recommendedTypeChecked],
    languageOptions: { parserOptions: { projectService: true, tsconfigRootDir: import.meta.dirname } },
  },
  {
    // Everything else (scripts, config files) gets the syntax-only rules.
    ignores: ['src/**/*.{ts,tsx}'],
    extends: [tseslint.configs.recommended],
  }
)
