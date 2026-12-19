export const PORTFOLIO_TABS = ['holdings', 'targets', 'securities', 'import', 'accounts'] as const
export type PortfolioTab = (typeof PORTFOLIO_TABS)[number]

export const parsePortfolioTab = (search: URLSearchParams): PortfolioTab => {
  const tab = search.get('tab')
  return PORTFOLIO_TABS.includes(tab as PortfolioTab) ? (tab as PortfolioTab) : 'holdings'
}

/** Inverse of parsePortfolioTab; the default is left out of the URL. */
export const toPortfolioSearch = (tab: PortfolioTab) => new URLSearchParams(tab === 'holdings' ? {} : { tab })
