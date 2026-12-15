// Lints the API documentation page (ui) and its build configuration: npm run lint
import js from '@eslint/js';
import globals from 'globals';

export default [
  { ignores: ['wwwroot/', 'node_modules/', 'bin/', 'obj/'] },
  js.configs.recommended,
  {
    files: ['ui/**/*.js'],
    languageOptions: { globals: globals.browser },
  },
  {
    files: ['*.config.js'],
    languageOptions: { globals: globals.node },
  },
];
