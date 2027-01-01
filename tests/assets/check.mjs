import compat from 'eslint-plugin-compat';
import { globSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { ESLint } from 'eslint';
import js from '@eslint/js';
import globals from 'globals';
import stylelint from 'stylelint';
import prettier from 'prettier';
import { checkSelectors } from './selectors.mjs';

process.chdir(fileURLToPath(new URL('../../', import.meta.url)));
const files = globSync(
  [
    'Hyper/{Scripts,Styles}/**/*.{css,js}',
    'Hyper/**/*.hyper.css',
    'Hyper.UI/{Scripts,Styles}/**/*.{css,js}',
    'Hyper.UI/**/*.hyper.css',
    'samples/Site/**/*.{css,js}',
    'samples/Demo/Pages/*.css',
    'samples/Shared/*.css',
    'samples/Skirmish/Ui/*.css',
    'tests/assets/*.mjs',
  ],
  { exclude: ['**/node_modules/**', '**/bin/**', '**/obj/**', 'Hyper/Scripts/datastar.js'] },
).sort();
const css = files.filter((file) => file.endsWith('.css'));
const write = process.argv.includes('--write');
for (const file of files) {
  const source = readFileSync(file, 'utf8');
  const formatted = await prettier.format(source, { filepath: file, singleQuote: true, printWidth: 110 });
  if (source === formatted) continue;
  if (write) writeFileSync(file, formatted);
  else {
    console.error(file + ': run npm run format --prefix tests/assets');
    process.exitCode = 1;
  }
}
const eslint = new ESLint({
  overrideConfigFile: true,
  overrideConfig: [
    js.configs.recommended,
    {
      files: ['Hyper/Scripts/hyper-csrf.js'],
      languageOptions: { globals: { __HEADER__: 'readonly', __URL__: 'readonly' } },
    },
    {
      files: ['**/*.js'],
      plugins: { compat },
      settings: {
        browsers: [
          'last 2 Chrome versions',
          'last 2 Firefox versions',
          'last 2 Safari versions',
          'last 2 ios_saf versions',
        ],
      },
      rules: { 'compat/compat': 'error' },
      languageOptions: {
        globals: {
          ...globals.browser,
          hyperStorage: 'readonly',
          HyperClipboard: 'readonly',
          hyperTheme: 'readonly',
        },
      },
    },
    { files: ['**/*.mjs'], languageOptions: { globals: globals.node } },
    {
      rules: {
        'no-unused-vars': ['error', { caughtErrors: 'none' }],
        'no-empty': ['error', { allowEmptyCatch: true }],
        'no-implicit-globals': 'error',
        'no-eval': 'error',
      },
    },
  ],
});
const results = await eslint.lintFiles(files.filter((file) => file.endsWith('js')));
if (results.some((result) => result.errorCount)) {
  console.error((await eslint.loadFormatter('stylish')).format(results));
  process.exitCode = 1;
}
const report = await stylelint.lint({
  files: css,
  formatter: 'string',
  config: {
    rules: {
      'block-no-empty': true,
      'color-no-invalid-hex': true,
      'declaration-block-no-duplicate-properties': true,
      'declaration-block-no-shorthand-property-overrides': true,
      'no-duplicate-selectors': true,
      'property-no-unknown': true,
      'unit-no-unknown': true,
      'string-no-newline': true,
      'function-calc-no-unspaced-operator': true,
      'no-invalid-position-at-import-rule': true,
      'selector-pseudo-class-no-unknown': [true, { ignorePseudoClasses: ['navigation-source'] }],
      'declaration-property-value-no-unknown': true,
    },
  },
});
if (report.errored) {
  console.error(report.report);
  process.exitCode = 1;
}
for (const path of globSync('samples/**/*.css', {
  exclude: ['**/node_modules/**', '**/bin/**', '**/obj/**', '**/wwwroot/lib/**'],
})) {
  checkSelectors(readFileSync(path, 'utf8'), path);
}
console.log('Checked ' + files.length + ' source files.');
