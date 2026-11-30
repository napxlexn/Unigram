//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//
using System;
using Telegram.Common;
using Telegram.Navigation;
using Windows.UI.Composition;
using Windows.UI.Xaml.Media;

namespace Telegram.Controls.Media
{
    public abstract partial class PowerSavingBrushBase : XamlCompositionBrushBase
    {
        protected bool m_isConnected;
        protected CompositionBrush m_brush;

        private void PowerSavingPolicy_Changed(object sender, EventArgs e)
        {
            if (m_isConnected)
            {
                try
                {
                    UpdateBrushByDispatcher();
                }
                catch (Exception ex)
                {
                    Logger.Exception(ex);
                }
            }
        }

        private void UpdateBrushByDispatcher()
        {
            if (this.HasThreadAccess())
            {
                UpdateBrush();
            }
            else
            {
                this.BeginOnUIThread(UpdateConnectedBrush);
            }
        }

        // From the dispatcher, by which time the brush can have been taken off the tree: one built
        // then would be held by a brush nothing draws with.
        private void UpdateConnectedBrush()
        {
            if (m_isConnected)
            {
                UpdateBrush();
            }
        }

        private void UpdateBrush()
        {
            var enabled = PowerSavingPolicy.AreMaterialsEnabled;

            // Only when the kind is wrong - power saving raises Changed for more than the materials.
            // Released, not disposed, like Rebuild: this is the brush XAML is drawing with until the
            // new one is assigned, and a disposed one in a frame the compositor has yet to commit
            // fails the process with RO_E_CLOSED.
            if (m_brush != null && (m_brush is CompositionColorBrush) == enabled)
            {
                m_brush = null;
            }

            if (m_brush == null)
            {
                m_brush = enabled
                    ? OnUpdateBrush()
                    : BootStrapper.Current.Compositor.CreateColorBrush(FallbackColor);

                CompositionBrush = m_brush;
            }
        }

        protected abstract CompositionBrush OnUpdateBrush();

        /// <summary>
        /// Throws the effect away and builds it again, for parameters that are baked into the
        /// effect graph - the tint, typically - and so do nothing once it exists.
        /// </summary>
        protected void Rebuild()
        {
            if (!m_isConnected)
            {
                return;
            }

            // The old graph is released, not disposed: XAML may still have it in a frame the
            // compositor has yet to commit, and a disposed one there fails with RO_E_CLOSED.
            m_brush = null;
            UpdateBrushByDispatcher();
        }

        protected override void OnConnected()
        {
            PowerSavingPolicy.Changed += PowerSavingPolicy_Changed;

            try
            {
                UpdateBrush();
            }
            catch (Exception ex)
            {
                Logger.Exception(ex);
            }

            m_isConnected = true;
            base.OnConnected();
        }

        protected override void OnDisconnected()
        {
            PowerSavingPolicy.Changed -= PowerSavingPolicy_Changed;

            m_isConnected = false;

            // Released, not disposed - see Rebuild. The wrappers free the graph once collected.
            m_brush = null;

            CompositionBrush = null;

            base.OnDisconnected();
        }
    }
}
