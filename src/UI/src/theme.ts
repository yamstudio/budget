import type { ThemeConfig } from 'antd'

/** The app's brand colors. Everything else (Ant Design tokens, charts, map pin) derives from these. */
export const COLORS = {
  ink: '#22263f',
  primary: '#2b6cc4',
  positive: '#0b7d62',
  muted: '#5b6b86',
  page: '#f1f5fc',
  line: '#dfe6f2',
  over: '#8a4b00',
  marker: '#b45309',
}

export const theme: ThemeConfig = {
  token: {
    colorPrimary: COLORS.primary,
    colorSuccess: COLORS.positive,
    colorInfo: COLORS.primary,
    colorBgLayout: COLORS.page,
    colorTextBase: '#14213d',
    colorBorderSecondary: COLORS.line,
    borderRadius: 12,
    borderRadiusLG: 18,
    borderRadiusSM: 8,
    fontFamily: "-apple-system, BlinkMacSystemFont, 'SF Pro Text', 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif",
  },
  components: {
    Layout: { headerBg: COLORS.ink, bodyBg: COLORS.page },
    Menu: { darkItemBg: COLORS.ink, darkItemSelectedBg: COLORS.primary, itemBorderRadius: 10 },
    Button: { controlHeight: 36, controlHeightLG: 44, fontWeight: 500 },
    Drawer: { colorBgElevated: '#ffffff' },
  },
}

/** The theme with Ant Design's animations on or off (off when the system asks for reduced motion). */
export const withMotion = (base: ThemeConfig, motion: boolean): ThemeConfig => ({ ...base, token: { ...base.token, motion } })
