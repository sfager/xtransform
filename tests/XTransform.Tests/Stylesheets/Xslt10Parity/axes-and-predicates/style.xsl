<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:value-of select="count(//tag[. = 'y'])"/>|<xsl:value-of select="count(//book[tags/tag = 'x'])"/>|<xsl:value-of select="//tag[. = 'z']/ancestor::book/@id"/>|<xsl:value-of select="count(//book[3]/descendant-or-self::*)"/>|<xsl:value-of select="count(//title/following::title)"/>|<xsl:value-of select="count(//price/preceding::*)"/>|<xsl:value-of select="//book[author = 'Amy'][2]/@id"/>|<xsl:value-of select="//book[@year &gt; 1990 and @year &lt; 2000]/@id"/>|<xsl:value-of select="count(//@*)"/>|<xsl:value-of select="count(//node())"/>|<xsl:value-of select="count(//text())"/>|<xsl:value-of select="count(//comment())"/></xsl:template>
</xsl:stylesheet>
