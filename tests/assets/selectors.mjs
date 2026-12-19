import postcss from 'postcss';
import parser from 'postcss-selector-parser';

export function checkSelectors(source, path) {
  postcss.parse(source, { from: path }).walkRules((rule) => {
    parser((root) => {
      root.walk((node) => {
        if (node.type !== 'class' && !(node.type === 'attribute' && node.attribute === 'class')) return;
        if (node.value?.split(/\s+/).some((name) => /^(ui|hw)-/.test(name)))
          throw rule.error('Use a public data-hw or data-hw-part hook instead of ' + node.toString());
      });
    }).processSync(rule.selector);
  });
}
