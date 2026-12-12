import { Component, type ErrorInfo, type ReactNode } from 'react';

interface Props { children: ReactNode; onReload?: () => void }

export class ErrorBoundary extends Component<Props, { failed: boolean }> {
  state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.error(error, info.componentStack);
  }

  render() {
    if (!this.state.failed) return this.props.children;
    return (
      <div role="alert" className="error-box">
        <h1>Something went wrong</h1>
        <p>The page hit an unexpected problem. Your saved data is safe. Please reload the page and try again.</p>
        <button type="button" className="btn-primary" onClick={this.props.onReload ?? (() => window.location.reload())}>
          Reload page
        </button>
      </div>
    );
  }
}
