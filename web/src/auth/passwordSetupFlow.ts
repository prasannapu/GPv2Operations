const passwordSetupAuthorizationKey = 'gpv2.passwordSetupAuthorization'

export function authorizePasswordSetup(): void {
  sessionStorage.setItem(passwordSetupAuthorizationKey, 'verified-callback')
}

export function hasPasswordSetupAuthorization(): boolean {
  return sessionStorage.getItem(passwordSetupAuthorizationKey) === 'verified-callback'
}

export function clearPasswordSetupAuthorization(): void {
  sessionStorage.removeItem(passwordSetupAuthorizationKey)
}
