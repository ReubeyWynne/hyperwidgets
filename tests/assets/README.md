# Check the browser assets

Run these commands from the repository root with Node.js 24 and Chromium or Chrome installed.

```sh
npm ci --prefix tests/assets --ignore-scripts
npm run check --prefix tests/assets
CHROME_PATH="$(command -v chromium)" npm test --prefix tests/assets
```

Set `CHROME_PATH` to your browser executable. The tests run on isolated pages without starting the .NET application. Run `npm run format --prefix tests/assets` to apply Prettier and check the result.

ESLint and Stylelint cover the browser assets in Hyper, Hyper.UI and the sample stylesheets. ESLint checks browser APIs against the last two versions of Chrome, Firefox, Safari and iOS Safari. Prettier also checks the test scripts. The selector check scans sample stylesheets for private `.ui-*` and `.hw-*` classes. Use public `data-hw` and `data-hw-part` attributes or your own classes.

The .NET test suite uses Roslyn to check C# string literals in Hyper, Hyper.UI and the samples. It flags strings of at least 512 characters that contain common CSS or JavaScript syntax. Keep static browser code in the corresponding asset files.
