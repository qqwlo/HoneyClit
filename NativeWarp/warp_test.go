package main

import (
	"context"
	"crypto/ecdh"
	"crypto/rand"
	"encoding/base64"
	"encoding/json"
	"fmt"
	M "github.com/sagernet/sing/common/metadata"
	"github.com/sagernet/sing/common/uot"
	"github.com/sagernet/sing/protocol/socks"
	"github.com/sagernet/sing/protocol/socks/socks5"
	"io"
	"net"
	"net/http"
	"net/netip"
	"strings"
	"testing"
	"time"
)

type mock struct {
	pub       string
	calls     int
	clientKey string
}

func (m *mock) RoundTrip(r *http.Request) (*http.Response, error) {
	m.calls++
	if r.URL.Host != "api.cloudflareclient.com" {
		return nil, invalid
	}
	if r.Method == "POST" {
		var body map[string]string
		if json.NewDecoder(r.Body).Decode(&body) != nil || !validKey(body["key"]) || body["tos"] == "" {
			return nil, invalid
		}
		m.clientKey = body["key"]
	} else if r.Header.Get("Authorization") != "Bearer fixture" {
		return nil, invalid
	}
	return &http.Response{StatusCode: 200, Body: io.NopCloser(strings.NewReader(fmt.Sprintf(`{"result":{"id":"fixture","token":"fixture","config":{"interface":{"addresses":{"v4":"10.0.0.2","v6":"fd00::2"}},"peers":[{"public_key":"%s"}]}}}`, m.pub)))}, nil
}
func TestTunnel(t *testing.T) {
	for _, ver := range []string{"2.0", "3.0", "3.1"} {
		t.Run(ver, func(t *testing.T) {
			k, _ := ecdh.X25519().GenerateKey(rand.Reader)
			m := &mock{pub: base64.StdEncoding.EncodeToString(k.PublicKey().Bytes())}
			config, e := register(context.Background(), &http.Client{Transport: m}, ver, true)
			if e != nil || m.calls != 2 {
				t.Fatal("registration")
			}
			for _, bad := range []string{"PostUp = x", "Endpoint = 127.0.0.1:1234", "[Peer]", "PrivateKey = x"} {
				if _, e = parse(config + "\n" + bad); e == nil {
					t.Fatal("unsafe profile accepted")
				}
			}
			first, err := bindingRequest()
			second, err2 := bindingRequest()
			if err != nil || err2 != nil || first == second || !packet(first) {
				t.Fatal("binding request")
			}
			config = strings.Replace(config, "[Peer]", "I1 = "+first+"\n[Peer]", 1)
			if _, err := parse(strings.Replace(config, "Jc = 19", "Jc = 25", 1)); err != nil {
				t.Fatal("Jc 25 rejected")
			}
			if _, err := parse(strings.Replace(config, "Jc = 19", "Jc = 26", 1)); err == nil {
				t.Fatal("Jc limit")
			}
			p, e := parse(config)
			if e != nil {
				t.Fatal(e)
			}
			sock, e := net.ListenPacket("udp4", "127.0.0.1:0")
			if e != nil {
				t.Fatal(e)
			}
			port := sock.LocalAddr().(*net.UDPAddr).Port
			sock.Close()
			server := profile{mtu: 1280, addresses: []netip.Addr{netip.MustParseAddr("10.0.0.1")},
				config: fmt.Sprintf("listen_port=%d\nprivate_key=%x\npublic_key=%s\nallowed_ip=10.0.0.2/32\n", port, k.Bytes(), keyHex(m.clientKey))}
			sd, ss, e := server.open(netip.MustParseAddrPort("127.0.0.1:1"))
			if e != nil {
				t.Fatal("server", e)
			}
			defer sd.Close()
			cd, cs, e := p.open(netip.MustParseAddrPort(fmt.Sprintf("127.0.0.1:%d", port)))
			if e != nil {
				t.Fatal("client", e)
			}
			defer cd.Close()
			addr := netip.MustParseAddrPort("10.0.0.1:8080")
			listener, e := ss.ListenTCPAddrPort(addr)
			if e != nil {
				t.Fatal(e)
			}
			defer listener.Close()
			go func() {
				c, e := listener.Accept()
				if e == nil {
					defer c.Close()
					io.CopyN(c, c, 4)
				}
			}()
			u, e := ss.ListenUDPAddrPort(addr)
			if e != nil {
				t.Fatal(e)
			}
			defer u.Close()
			go func() {
				b := make([]byte, 16)
				n, remote, e := u.ReadFrom(b)
				if e == nil {
					u.WriteTo(b[:n], remote)
				}
			}()
			for _, udp := range []bool{false, true} {
				a, b := net.Pipe()
				defer a.Close()
				go serve(b, cs, "fixture", p.addresses)
				a.SetDeadline(time.Now().Add(6 * time.Second))
				target := M.SocksaddrFromNet(net.TCPAddrFromAddrPort(addr))
				dest := target
				if udp {
					dest = uot.RequestDestination(2)
				}
				_, e = socks.ClientHandshake5(a, socks5.CommandConnect, dest, "honey", "fixture")
				if e != nil {
					t.Fatal(e)
				}
				var tunnel net.Conn = a
				if udp {
					req := uot.Request{IsConnect: true, Destination: target}
					if uot.WriteRequest(a, req) != nil {
						t.Fatal("uot")
					}
					tunnel = uot.NewConn(a, req)
				}
				if _, e = tunnel.Write([]byte("test")); e != nil {
					t.Fatal(e)
				}
				var data [4]byte
				if _, e = io.ReadFull(tunnel, data[:]); e != nil || string(data[:]) != "test" {
					t.Fatal("echo", udp, e)
				}
				a.Close()
			}
		})
	}
}
